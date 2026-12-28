using System;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Domain.TriageAndPriority.Events;
using HospitalFlow.Scheduling.Contracts;
using HospitalFlow.Scheduling.Diagnostics;
using HospitalFlow.Scheduling.Exceptions;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Workers;

/// <summary>
/// Worker asincrono dello stadio di triage.
/// Estrae un paziente dalla sala d'attesa, acquisisce un infermiere in mutua esclusione,
/// completa il triage, inserisce il paziente nello scheduler medico e rilascia
/// IMMEDIATAMENTE l'infermiere (nessun hold-and-wait tra stadi).
/// </summary>
public sealed class NurseTriageWorker
{
    private readonly IWaitingRoomBuffer _waitingRoom;
    private readonly IStaffPool<Nurse> _nursePool;
    private readonly IPatientQueueEnqueuer _queueEnqueuer;
    private readonly TimeConfiguration _timeConfiguration;
    private readonly TimeProvider _timeProvider;
    private readonly IDomainEventSink _eventSink;

    public NurseTriageWorker(
        IWaitingRoomBuffer waitingRoom,
        IStaffPool<Nurse> nursePool,
        IPatientQueueEnqueuer queueEnqueuer,
        TimeConfiguration timeConfiguration,
        TimeProvider timeProvider,
        IDomainEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(waitingRoom);
        ArgumentNullException.ThrowIfNull(nursePool);
        ArgumentNullException.ThrowIfNull(queueEnqueuer);
        ArgumentNullException.ThrowIfNull(timeConfiguration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(eventSink);

        _waitingRoom = waitingRoom;
        _nursePool = nursePool;
        _queueEnqueuer = queueEnqueuer;
        _timeConfiguration = timeConfiguration;
        _timeProvider = timeProvider;
        _eventSink = eventSink;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var patient = await _waitingRoom.DequeueAsync(cancellationToken).ConfigureAwait(false);
            if (patient is null)
            {
                break;
            }

            TriageCompleted triageCompletedEvent;

            // Il rilascio dell'infermiere è garantito dal using anche in caso di eccezione o cancellazione.
            using (var nurseLease = await _nursePool.AcquireAsync(cancellationToken).ConfigureAwait(false))
            {
                var nurse = nurseLease.Staff;
                var startedAt = _timeProvider.GetUtcNow();
                if (patient.AdmittedAt is not null && startedAt < patient.AdmittedAt.Value)
                {
                    startedAt = patient.AdmittedAt.Value;
                }

                nurse.StartTriage(patient, startedAt);

                var realDuration = _timeConfiguration.ToRealDuration(patient.EstimatedDurations.TriageDuration);
                if (realDuration > TimeSpan.Zero)
                {
                    await Task.Delay(realDuration, _timeProvider, cancellationToken).ConfigureAwait(false);
                }

                var completedAt = _timeProvider.GetUtcNow();
                if (completedAt < startedAt)
                {
                    completedAt = startedAt;
                }

                var triage = nurse.CompleteTriage(patient, completedAt);
                var enqueueResult = _queueEnqueuer.TryEnqueue(patient, triage.CompletedAt);
                if (!enqueueResult.Succeeded)
                {
                    throw new SchedulingException(
                        enqueueResult.FailureReason ?? SchedulingErrorReason.InvalidPatientState,
                        enqueueResult.Message ?? $"Impossibile accodare il paziente {patient.Id} al termine del triage.",
                        patient.Id);
                }

                triageCompletedEvent = new TriageCompleted(
                    patient.Id,
                    nurse.Id,
                    patient.InitialCode,
                    triage.AssignedCode,
                    triage.Duration,
                    triage.CompletedAt);
            }

            // Pubblicazione dell'evento fuori da qualsiasi lease o lock critico.
            _eventSink.Publish(triageCompletedEvent);
        }
    }
}

