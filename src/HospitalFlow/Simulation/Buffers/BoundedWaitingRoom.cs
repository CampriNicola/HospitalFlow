using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Admissions.Entities;
using HospitalFlow.Domain.Admissions.Events;
using HospitalFlow.Domain.Admissions.Policies;
using HospitalFlow.Domain.Admissions.ValueObjects;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Simulation.Contracts;
using HospitalFlow.Simulation.Models;

namespace HospitalFlow.Simulation.Buffers;

/// <summary>
/// Wrapper thread-safe, asincrono e non bloccante attorno all'entità di dominio pura <see cref="WaitingRoom"/>.
/// Previene race condition, violazione della capienza N, livelock e starvation (FIFO per produttori e consumatori).
/// Tutte le sezioni critiche sono minime, sincrone e prive di I/O o <c>await</c>.
/// </summary>
public sealed class BoundedWaitingRoom : IWaitingRoomBuffer
{
    private sealed class PendingProducer(
        Patient patient,
        TaskCompletionSource<PatientAdmissionResult> completion)
    {
        public Patient Patient { get; } = patient;
        public TaskCompletionSource<PatientAdmissionResult> Completion { get; } = completion;
    }

    private readonly Lock _sync = new();
    private readonly WaitingRoom _waitingRoom;
    private readonly Queue<Patient> _queue = new();
    private readonly LinkedList<PendingProducer> _producerWaiters = [];
    private readonly LinkedList<TaskCompletionSource<Patient?>> _consumerWaiters = [];
    private readonly TimeProvider _timeProvider;
    private readonly IDomainEventSink _eventSink;

    private long _totalAdmitted;
    private long _totalDiverted;
    private long _totalReleased;
    private bool _isCompleted;

    public BoundedWaitingRoom(
        int capacity,
        IAdmissionPolicy admissionPolicy,
        TimeProvider timeProvider,
        IDomainEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(admissionPolicy);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(eventSink);

        _waitingRoom = new WaitingRoom(capacity, admissionPolicy);
        _timeProvider = timeProvider;
        _eventSink = eventSink;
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

    public ValueTask<PatientAdmissionResult> AdmitAsync(
        Patient patient,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patient);

        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<PatientAdmissionResult>(cancellationToken);
        }

        PatientAdmitted? admittedEvent = null;
        PatientDiverted? divertedEvent = null;
        PatientAdmissionResult? immediateResult = null;
        PendingProducer? pendingProducer = null;

        var now = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            if (_isCompleted)
            {
                immediateResult = PatientAdmissionResult.Closed(
                    _waitingRoom.CurrentOccupancy,
                    _waitingRoom.Capacity);
            }
            else if (_waitingRoom.CanAdmit && _producerWaiters.Count == 0)
            {
                var decision = AdmitCoreLocked(patient, now, out admittedEvent, out divertedEvent);
                immediateResult = decision;
            }
            else
            {
                var decision = _waitingRoom.Admit(patient, now);

                if (decision.Outcome == AdmissionOutcome.Diverted)
                {
                    _totalDiverted++;
                    divertedEvent = new PatientDiverted(
                        patient.Id,
                        patient.InitialCode,
                        decision.Reason ?? "Sala d'attesa piena.",
                        now);

                    immediateResult = PatientAdmissionResult.Diverted(
                        _waitingRoom.CurrentOccupancy,
                        _waitingRoom.Capacity,
                        divertedEvent.Reason);
                }
                else if (decision.Outcome == AdmissionOutcome.Wait)
                {
                    var tcs = new TaskCompletionSource<PatientAdmissionResult>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    pendingProducer = new PendingProducer(patient, tcs);
                    _producerWaiters.AddLast(pendingProducer);
                }
                else
                {
                    // Percorso difensivo se la policy consente l'ammissione nonostante la coda.
                    _totalAdmitted++;
                    admittedEvent = new PatientAdmitted(
                        patient.Id,
                        _waitingRoom.CurrentOccupancy,
                        _waitingRoom.Capacity,
                        now);

                    HandOffOrEnqueueLocked(patient);
                    immediateResult = PatientAdmissionResult.Admitted(
                        _waitingRoom.CurrentOccupancy,
                        _waitingRoom.Capacity);
                }
            }
        }

        if (admittedEvent is not null)
        {
            _eventSink.Publish(admittedEvent);
        }

        if (divertedEvent is not null)
        {
            _eventSink.Publish(divertedEvent);
        }

        if (immediateResult.HasValue)
        {
            return ValueTask.FromResult(immediateResult.Value);
        }

        return WaitForAdmissionAsync(pendingProducer!, cancellationToken);
    }

    public ValueTask<Patient?> DequeueAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<Patient?>(cancellationToken);
        }

        Patient? patient = null;
        TaskCompletionSource<Patient?>? waiter = null;
        PendingProducer? promotedProducer = null;
        PatientAdmitted? promotedAdmittedEvent = null;
        var completedAndEmpty = false;

        var now = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            if (_queue.Count > 0)
            {
                patient = _queue.Dequeue();
                _waitingRoom.Release(patient.Id);
                _totalReleased++;

                promotedProducer = TryPromoteWaitingProducerLocked(now, out promotedAdmittedEvent);
            }
            else if (_isCompleted)
            {
                completedAndEmpty = true;
            }
            else
            {
                waiter = new TaskCompletionSource<Patient?>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _consumerWaiters.AddLast(waiter);
            }
        }

        if (promotedProducer is not null && promotedAdmittedEvent is not null)
        {
            _eventSink.Publish(promotedAdmittedEvent);
            promotedProducer.Completion.TrySetResult(
                PatientAdmissionResult.Admitted(
                    promotedAdmittedEvent.CurrentOccupancy,
                    promotedAdmittedEvent.Capacity));
        }

        if (patient is not null)
        {
            return ValueTask.FromResult<Patient?>(patient);
        }

        if (completedAndEmpty)
        {
            return ValueTask.FromResult<Patient?>(null);
        }

        return WaitForConsumerAsync(waiter!, cancellationToken);
    }

    public void Complete()
    {
        List<TaskCompletionSource<Patient?>>? consumersToRelease = null;
        List<PendingProducer>? producersToRelease = null;
        int currentOccupancy;
        int capacity;

        lock (_sync)
        {
            if (_isCompleted)
            {
                return;
            }

            _isCompleted = true;
            currentOccupancy = _waitingRoom.CurrentOccupancy;
            capacity = _waitingRoom.Capacity;

            if (_consumerWaiters.Count > 0)
            {
                consumersToRelease = [.. _consumerWaiters];
                _consumerWaiters.Clear();
            }

            if (_producerWaiters.Count > 0)
            {
                producersToRelease = [.. _producerWaiters];
                _producerWaiters.Clear();
            }
        }

        if (consumersToRelease is not null)
        {
            foreach (var consumer in consumersToRelease)
            {
                consumer.TrySetResult(null);
            }
        }

        if (producersToRelease is not null)
        {
            var closedResult = PatientAdmissionResult.Closed(currentOccupancy, capacity);
            foreach (var producer in producersToRelease)
            {
                producer.Completion.TrySetResult(closedResult);
            }
        }
    }

    public WaitingRoomSnapshot GetSnapshot()
    {
        var capturedAt = _timeProvider.GetUtcNow();

        lock (_sync)
        {
            return new WaitingRoomSnapshot(
                Capacity: _waitingRoom.Capacity,
                CurrentOccupancy: _waitingRoom.CurrentOccupancy,
                MaxOccupancyObserved: _waitingRoom.MaxOccupancyObserved,
                TotalAdmitted: _totalAdmitted,
                TotalDiverted: _totalDiverted,
                TotalReleased: _totalReleased,
                WaitingProducers: _producerWaiters.Count,
                WaitingConsumers: _consumerWaiters.Count,
                IsCompleted: _isCompleted,
                CapturedAt: capturedAt);
        }
    }

    private PatientAdmissionResult AdmitCoreLocked(
        Patient patient,
        DateTimeOffset now,
        out PatientAdmitted? admittedEvent,
        out PatientDiverted? divertedEvent)
    {
        admittedEvent = null;
        divertedEvent = null;

        var decision = _waitingRoom.Admit(patient, now);

        if (decision.Outcome == AdmissionOutcome.Admitted)
        {
            _totalAdmitted++;
            admittedEvent = new PatientAdmitted(
                patient.Id,
                _waitingRoom.CurrentOccupancy,
                _waitingRoom.Capacity,
                now);

            HandOffOrEnqueueLocked(patient);
            return PatientAdmissionResult.Admitted(
                _waitingRoom.CurrentOccupancy,
                _waitingRoom.Capacity);
        }

        if (decision.Outcome == AdmissionOutcome.Diverted)
        {
            _totalDiverted++;
            divertedEvent = new PatientDiverted(
                patient.Id,
                patient.InitialCode,
                decision.Reason ?? "Sala d'attesa piena.",
                now);

            return PatientAdmissionResult.Diverted(
                _waitingRoom.CurrentOccupancy,
                _waitingRoom.Capacity,
                divertedEvent.Reason);
        }

        throw new InvalidOperationException($"Esito di ammissione inatteso: {decision.Outcome}.");
    }

    private void HandOffOrEnqueueLocked(Patient patient)
    {
        while (_consumerWaiters.First is not null)
        {
            var node = _consumerWaiters.First;
            _consumerWaiters.RemoveFirst();

            if (node.Value.TrySetResult(patient))
            {
                _waitingRoom.Release(patient.Id);
                _totalReleased++;
                return;
            }
        }

        _queue.Enqueue(patient);
    }

    private PendingProducer? TryPromoteWaitingProducerLocked(
        DateTimeOffset now,
        out PatientAdmitted? admittedEvent)
    {
        admittedEvent = null;

        while (_waitingRoom.CanAdmit && _producerWaiters.First is not null)
        {
            var node = _producerWaiters.First;
            _producerWaiters.RemoveFirst();
            var pending = node.Value;

            if (pending.Completion.Task.IsCompleted)
            {
                continue;
            }

            var admissionTimestamp = now < pending.Patient.ArrivedAt
                ? pending.Patient.ArrivedAt
                : now;

            var decision = _waitingRoom.Admit(pending.Patient, admissionTimestamp);
            if (decision.Outcome == AdmissionOutcome.Admitted)
            {
                _totalAdmitted++;
                admittedEvent = new PatientAdmitted(
                    pending.Patient.Id,
                    _waitingRoom.CurrentOccupancy,
                    _waitingRoom.Capacity,
                    admissionTimestamp);

                HandOffOrEnqueueLocked(pending.Patient);
                return pending;
            }
        }

        return null;
    }

    private async ValueTask<PatientAdmissionResult> WaitForAdmissionAsync(
        PendingProducer pendingProducer,
        CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken.Register(
            static state =>
            {
                var (buffer, pending, token) =
                    ((BoundedWaitingRoom, PendingProducer, CancellationToken))state!;
                buffer.CancelProducer(pending, token);
            },
            (this, pendingProducer, cancellationToken));

        return await pendingProducer.Completion.Task.ConfigureAwait(false);
    }

    private async ValueTask<Patient?> WaitForConsumerAsync(
        TaskCompletionSource<Patient?> waiter,
        CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken.Register(
            static state =>
            {
                var (buffer, pendingWaiter, token) =
                    ((BoundedWaitingRoom, TaskCompletionSource<Patient?>, CancellationToken))state!;
                buffer.CancelConsumer(pendingWaiter, token);
            },
            (this, waiter, cancellationToken));

        return await waiter.Task.ConfigureAwait(false);
    }

    private void CancelProducer(PendingProducer pending, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            _producerWaiters.Remove(pending);
        }

        pending.Completion.TrySetCanceled(cancellationToken);
    }

    private void CancelConsumer(TaskCompletionSource<Patient?> waiter, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            _consumerWaiters.Remove(waiter);
        }

        waiter.TrySetCanceled(cancellationToken);
    }
}

