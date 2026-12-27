using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Exceptions;
using HospitalFlow.Domain.TriageAndPriority.Events;
using HospitalFlow.Domain.TriageAndPriority.Policies;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Scheduling.Contracts;
using HospitalFlow.Scheduling.Diagnostics;
using HospitalFlow.Scheduling.Exceptions;
using HospitalFlow.Scheduling.Models;
using HospitalFlow.Scheduling.Policies;

namespace HospitalFlow.Scheduling;

/// <summary>
/// Scheduler concorrente e non bloccante per la coda medica di HospitalFlow.
/// Gestisce code distinte per <see cref="TriageCode"/> con ordinamento FIFO interno,
/// promozione anti-starvation (aging), gestione esplicita degli errori della pipeline
/// e chiusura ordinata (graceful shutdown / drain).
/// </summary>
public sealed class PriorityPatientScheduler :
    IPatientQueueEnqueuer,
    IPatientQueueDequeuer,
    IAgingScheduler,
    ISchedulingLifecycle,
    ISchedulingSnapshotProvider
{
    private const int PriorityCount = 5; // White(0)..Red(4)
    private static readonly TimeSpan MinimumTimerInterval = TimeSpan.FromMilliseconds(1);

    private readonly Lock _sync = new();
    private readonly LinkedList<QueuedPatient>[] _queues;
    private readonly int[] _maxLengthByCode = new int[PriorityCount];
    private readonly long[] _enqueuedByCode = new long[PriorityCount];
    private readonly long[] _dequeuedByCode = new long[PriorityCount];
    private readonly long[] _promotedInByCode = new long[PriorityCount];
    private readonly long[] _promotedOutByCode = new long[PriorityCount];
    private readonly HashSet<PatientId> _queuedPatientIds = [];
    private readonly LinkedList<TaskCompletionSource<Patient?>> _waiters = [];

    private readonly IAgingPolicy? _agingPolicy;
    private readonly IPriorityOrderStrategy _priorityOrderStrategy;
    private readonly TimeProvider _timeProvider;
    private readonly IPriorityPromotionSink? _promotionSink;
    private readonly TimeSpan _agingCheckInterval;

    private long _nextSequenceNumber;
    private long _totalEnqueued;
    private long _totalDequeued;
    private long _totalPromotions;
    private int _currentCount;
    private int _maxTotalLengthObserved;
    private bool _isCompleted;

    public PriorityPatientScheduler(
        AgingConfiguration agingConfiguration,
        TimeConfiguration timeConfiguration,
        IPriorityOrderStrategy? priorityOrderStrategy = null,
        TimeProvider? timeProvider = null,
        IPriorityPromotionSink? promotionSink = null)
    {
        ArgumentNullException.ThrowIfNull(agingConfiguration);
        ArgumentNullException.ThrowIfNull(timeConfiguration);

        agingConfiguration.Validate();
        timeConfiguration.Validate();

        _agingPolicy = agingConfiguration.CreatePolicy();
        _priorityOrderStrategy = priorityOrderStrategy ?? new EffectiveCodeFifoStrategy();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _promotionSink = promotionSink;

        var scaledInterval = timeConfiguration.ToRealDuration(agingConfiguration.CheckInterval);
        _agingCheckInterval = scaledInterval < MinimumTimerInterval ? MinimumTimerInterval : scaledInterval;

        _queues = new LinkedList<QueuedPatient>[PriorityCount];
        for (var i = 0; i < PriorityCount; i++)
        {
            _queues[i] = [];
        }
    }

    public bool IsCompleted
    {
        get
        {
            lock (_sync)
            {
                return _isCompleted;
            }
        }
    }

    public void Enqueue(Patient patient, DateTimeOffset enqueuedAt)
    {
        var result = TryEnqueue(patient, enqueuedAt);
        if (!result.Succeeded)
        {
            throw new SchedulingException(
                result.FailureReason ?? SchedulingErrorReason.InvalidPatientState,
                result.Message ?? "Impossibile accodare il paziente nello scheduler.",
                patient?.Id);
        }
    }

    public EnqueueResult TryEnqueue(Patient patient, DateTimeOffset enqueuedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);

        lock (_sync)
        {
            if (_isCompleted)
            {
                return EnqueueResult.Failure(
                    SchedulingErrorReason.SchedulerCompleted,
                    $"Impossibile accodare il paziente {patient.Id}: lo scheduler è stato chiuso.");
            }

            if (patient.Status != PatientStatus.InMedicalQueue)
            {
                return EnqueueResult.Failure(
                    SchedulingErrorReason.InvalidPatientState,
                    $"Impossibile accodare il paziente {patient.Id}: stato atteso {PatientStatus.InMedicalQueue}, stato corrente {patient.Status}.");
            }

            if (patient.EnteredMedicalQueueAt is not null && enqueuedAt < patient.EnteredMedicalQueueAt.Value)
            {
                return EnqueueResult.Failure(
                    SchedulingErrorReason.InvalidTimestamp,
                    $"L'istante di accodamento ({enqueuedAt:O}) del paziente {patient.Id} precede l'ingresso in coda medica ({patient.EnteredMedicalQueueAt.Value:O}).");
            }

            if (_queuedPatientIds.Contains(patient.Id))
            {
                return EnqueueResult.Failure(
                    SchedulingErrorReason.DuplicatePatient,
                    $"Il paziente {patient.Id} è già presente nella coda medica.");
            }

            var code = patient.EffectiveCode;
            var codeIndex = (int)code;
            var sequenceNumber = ++_nextSequenceNumber;

            _totalEnqueued++;
            _enqueuedByCode[codeIndex]++;

            // Consegna diretta se esiste già un consumatore in attesa asincrona.
            // Le continuation vengono sempre eseguite asincronamente (RunContinuationsAsynchronously)
            // quindi TrySetResult non invoca codice esterno dentro il lock.
            while (_waiters.First is not null)
            {
                var waiterNode = _waiters.First;
                _waiters.RemoveFirst();

                if (waiterNode.Value.TrySetResult(patient))
                {
                    _totalDequeued++;
                    _dequeuedByCode[codeIndex]++;
                    return EnqueueResult.Success(sequenceNumber, code);
                }
            }

            var entry = new QueuedPatient(patient, sequenceNumber, enqueuedAt, code);
            _queues[codeIndex].AddLast(entry);
            _queuedPatientIds.Add(patient.Id);
            _currentCount++;

            if (_queues[codeIndex].Count > _maxLengthByCode[codeIndex])
            {
                _maxLengthByCode[codeIndex] = _queues[codeIndex].Count;
            }

            if (_currentCount > _maxTotalLengthObserved)
            {
                _maxTotalLengthObserved = _currentCount;
            }

            return EnqueueResult.Success(sequenceNumber, code);
        }
    }

    public bool TryDequeue(out Patient? patient)
    {
        List<PatientPriorityPromoted>? promotions;
        var now = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            promotions = ApplyAgingCore(now);
            patient = DequeueNextCore();
        }

        NotifyPromotions(promotions);
        return patient is not null;
    }

    public ValueTask<Patient?> DequeueAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<Patient?>(cancellationToken);
        }

        List<PatientPriorityPromoted>? promotions;
        Patient? immediatePatient = null;
        TaskCompletionSource<Patient?>? waiter = null;
        var completedAndEmpty = false;
        var now = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            promotions = ApplyAgingCore(now);
            immediatePatient = DequeueNextCore();

            if (immediatePatient is null)
            {
                if (_isCompleted)
                {
                    completedAndEmpty = true;
                }
                else
                {
                    waiter = new TaskCompletionSource<Patient?>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _waiters.AddLast(waiter);
                }
            }
        }

        NotifyPromotions(promotions);

        if (immediatePatient is not null)
        {
            return ValueTask.FromResult<Patient?>(immediatePatient);
        }

        if (completedAndEmpty)
        {
            return ValueTask.FromResult<Patient?>(null);
        }

        return WaitForPatientAsync(waiter!, cancellationToken);
    }

    public IReadOnlyList<PatientPriorityPromoted> ApplyAging(DateTimeOffset currentTime)
    {
        List<PatientPriorityPromoted>? promotions;

        lock (_sync)
        {
            promotions = ApplyAgingCore(currentTime);
        }

        if (promotions is null || promotions.Count == 0)
        {
            return [];
        }

        NotifyPromotions(promotions);
        return promotions;
    }

    public async Task RunAgingLoopAsync(CancellationToken cancellationToken)
    {
        if (_agingPolicy is null)
        {
            return;
        }

        using var timer = new PeriodicTimer(_agingCheckInterval, _timeProvider);

        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            if (IsCompletedAndEmpty())
            {
                break;
            }

            ApplyAging(_timeProvider.GetUtcNow());
        }
    }

    public void Complete()
    {
        List<TaskCompletionSource<Patient?>>? waitersToRelease = null;

        lock (_sync)
        {
            if (_isCompleted)
            {
                return;
            }

            _isCompleted = true;

            if (_waiters.Count > 0)
            {
                waitersToRelease = [.. _waiters];
                _waiters.Clear();
            }
        }

        if (waitersToRelease is null)
        {
            return;
        }

        foreach (var waiter in waitersToRelease)
        {
            waiter.TrySetResult(null);
        }
    }

    public SchedulingSnapshot GetSnapshot()
    {
        var capturedAt = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            var byPriority = new Dictionary<TriageCode, QueuePriorityMetrics>(PriorityCount);

            for (var i = 0; i < PriorityCount; i++)
            {
                var code = (TriageCode)i;
                byPriority[code] = new QueuePriorityMetrics(
                    code,
                    _queues[i].Count,
                    _maxLengthByCode[i],
                    _enqueuedByCode[i],
                    _dequeuedByCode[i],
                    _promotedInByCode[i],
                    _promotedOutByCode[i]);
            }

            return new SchedulingSnapshot(
                CurrentCount: _currentCount,
                MaxTotalLengthObserved: _maxTotalLengthObserved,
                TotalEnqueued: _totalEnqueued,
                TotalDequeued: _totalDequeued,
                TotalPromotions: _totalPromotions,
                WaitingConsumers: _waiters.Count,
                IsCompleted: _isCompleted,
                CapturedAt: capturedAt,
                ByPriority: new ReadOnlyDictionary<TriageCode, QueuePriorityMetrics>(byPriority));
        }
    }

    private async ValueTask<Patient?> WaitForPatientAsync(
        TaskCompletionSource<Patient?> waiter,
        CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken.Register(
            static state =>
            {
                var (scheduler, pendingWaiter, token) =
                    ((PriorityPatientScheduler, TaskCompletionSource<Patient?>, CancellationToken))state!;
                scheduler.CancelWaiter(pendingWaiter, token);
            },
            (this, waiter, cancellationToken));

        return await waiter.Task.ConfigureAwait(false);
    }

    private void CancelWaiter(TaskCompletionSource<Patient?> waiter, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            _waiters.Remove(waiter);
        }

        waiter.TrySetCanceled(cancellationToken);
    }

    private bool IsCompletedAndEmpty()
    {
        lock (_sync)
        {
            return _isCompleted && _currentCount == 0;
        }
    }

    private Patient? DequeueNextCore()
    {
        if (_currentCount == 0)
        {
            return null;
        }

        Span<int> counts = stackalloc int[PriorityCount];
        for (var i = 0; i < PriorityCount; i++)
        {
            counts[i] = _queues[i].Count;
        }

        if (!_priorityOrderStrategy.TrySelectNextCode(counts, out var selectedCode))
        {
            return null;
        }

        var selectedIndex = (int)selectedCode;
        var queue = _queues[selectedIndex];
        var node = queue.First;

        if (node is null)
        {
            return null;
        }

        queue.RemoveFirst();
        var entry = node.Value;

        _queuedPatientIds.Remove(entry.Patient.Id);
        _currentCount--;
        _totalDequeued++;
        _dequeuedByCode[selectedIndex]++;

        return entry.Patient;
    }

    private List<PatientPriorityPromoted>? ApplyAgingCore(DateTimeOffset currentTime)
    {
        if (_agingPolicy is null || _currentCount == 0)
        {
            return null;
        }

        List<PatientPriorityPromoted>? promotions = null;

        // Scansione dall'alto verso il basso (Orange -> White):
        // impedisce che lo stesso paziente venga promosso più di una volta nello stesso ciclo.
        for (var codeIndex = PriorityCount - 2; codeIndex >= 0; codeIndex--)
        {
            var queue = _queues[codeIndex];
            var node = queue.First;

            while (node is not null)
            {
                var nextNode = node.Next;
                var entry = node.Value;
                var patient = entry.Patient;

                if (patient.Status != PatientStatus.InMedicalQueue)
                {
                    throw new SchedulingException(
                        SchedulingErrorReason.InvalidPatientState,
                        $"Il paziente {patient.Id} in coda di scheduling si trova nello stato non valido {patient.Status}.",
                        patient.Id);
                }

                AgingPromotion? promotion;
                try
                {
                    promotion = patient.ApplyAgingIfEligible(_agingPolicy, currentTime);
                }
                catch (DomainInvariantException ex)
                {
                    throw new SchedulingException(
                        SchedulingErrorReason.AgingInvariantViolation,
                        $"Errore durante la promozione di priorità per aging del paziente {patient.Id}: {ex.Message}",
                        patient.Id,
                        ex);
                }

                if (promotion is not null)
                {
                    var targetIndex = (int)promotion.ToCode;
                    queue.Remove(node);

                    var promotedEntry = new QueuedPatient(
                        patient,
                        ++_nextSequenceNumber,
                        currentTime,
                        promotion.ToCode);

                    _queues[targetIndex].AddLast(promotedEntry);

                    _promotedOutByCode[codeIndex]++;
                    _promotedInByCode[targetIndex]++;
                    _totalPromotions++;

                    if (_queues[targetIndex].Count > _maxLengthByCode[targetIndex])
                    {
                        _maxLengthByCode[targetIndex] = _queues[targetIndex].Count;
                    }

                    promotions ??= [];
                    promotions.Add(new PatientPriorityPromoted(
                        promotion.PatientId,
                        promotion.FromCode,
                        promotion.ToCode,
                        patient.PromotionCount,
                        promotion.OccurredAt));
                }

                node = nextNode;
            }
        }

        return promotions;
    }

    private void NotifyPromotions(List<PatientPriorityPromoted>? promotions)
    {
        if (_promotionSink is null || promotions is null || promotions.Count == 0)
        {
            return;
        }

        foreach (var promotion in promotions)
        {
            _promotionSink.OnPriorityPromoted(promotion);
        }
    }
}

