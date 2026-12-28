using System;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Patients.Events;
using HospitalFlow.Domain.Treatments.Events;
using HospitalFlow.Domain.Treatments.Services;
using HospitalFlow.Scheduling.Contracts;
using HospitalFlow.Simulation.Contracts;
using HospitalFlow.Simulation.Staffing;

namespace HospitalFlow.Simulation.Workers;

/// <summary>
/// Worker asincrono dello stadio di trattamento e dimissione.
/// Preleva il paziente a priorità effettiva più alta dallo scheduler, acquisisce
/// le risorse necessarie rispettando sempre l'ordine globale <c>Nurse -&gt; Doctor</c>,
/// esegue il trattamento e rilascia le risorse in ordine inverso (<c>Doctor -&gt; Nurse</c>).
/// </summary>
public sealed class DoctorTreatmentWorker
{
    private readonly IPatientQueueDequeuer _queueDequeuer;
    private readonly HospitalStaffPools _staffPools;
    private readonly CollaborativeTreatmentService _collaborativeTreatmentService;
    private readonly TimeConfiguration _timeConfiguration;
    private readonly TimeProvider _timeProvider;
    private readonly IDomainEventSink _eventSink;

    public DoctorTreatmentWorker(
        IPatientQueueDequeuer queueDequeuer,
        HospitalStaffPools staffPools,
        CollaborativeTreatmentService collaborativeTreatmentService,
        TimeConfiguration timeConfiguration,
        TimeProvider timeProvider,
        IDomainEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(queueDequeuer);
        ArgumentNullException.ThrowIfNull(staffPools);
        ArgumentNullException.ThrowIfNull(collaborativeTreatmentService);
        ArgumentNullException.ThrowIfNull(timeConfiguration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(eventSink);

        _queueDequeuer = queueDequeuer;
        _staffPools = staffPools;
        _collaborativeTreatmentService = collaborativeTreatmentService;
        _timeConfiguration = timeConfiguration;
        _timeProvider = timeProvider;
        _eventSink = eventSink;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var patient = await _queueDequeuer.DequeueAsync(cancellationToken).ConfigureAwait(false);
            if (patient is null)
            {
                break;
            }

            var requiresCollaboration = _collaborativeTreatmentService.RequiresCollaboration(patient);
            PatientDischarged dischargedEvent;

            // Ordine globale di acquisizione: Nurse -> Doctor; rilascio inverso garantito: Doctor -> Nurse.
            using (var staffLease = await _staffPools
                       .AcquireForTreatmentAsync(requiresCollaboration, cancellationToken)
                       .ConfigureAwait(false))
            {
                var doctor = staffLease.Doctor;
                var assistingNurse = staffLease.AssistingNurse;

                var startedAt = _timeProvider.GetUtcNow();
                if (patient.EnteredMedicalQueueAt is not null && startedAt < patient.EnteredMedicalQueueAt.Value)
                {
                    startedAt = patient.EnteredMedicalQueueAt.Value;
                }

                var queueWait = patient.GetMedicalQueueWaitTime(startedAt) ?? TimeSpan.Zero;

                if (assistingNurse is not null)
                {
                    _collaborativeTreatmentService.StartCollaborativeTreatment(
                        patient,
                        assistingNurse,
                        doctor,
                        startedAt);
                }
                else
                {
                    doctor.StartTreatment(patient, startedAt);
                }

                _eventSink.Publish(new TreatmentStarted(
                    patient.Id,
                    doctor.Id,
                    patient.EffectiveCode,
                    queueWait,
                    startedAt,
                    assistingNurse?.Id));

                var realDuration = _timeConfiguration.ToRealDuration(patient.EstimatedDurations.TreatmentDuration);
                if (realDuration > TimeSpan.Zero)
                {
                    await Task.Delay(realDuration, _timeProvider, cancellationToken).ConfigureAwait(false);
                }

                var completedAt = _timeProvider.GetUtcNow();
                if (completedAt < startedAt)
                {
                    completedAt = startedAt;
                }

                var discharge = assistingNurse is not null
                    ? _collaborativeTreatmentService.CompleteCollaborativeTreatmentAndDischarge(
                        patient,
                        assistingNurse,
                        doctor,
                        completedAt)
                    : doctor.CompleteTreatmentAndDischarge(patient, completedAt);

                dischargedEvent = new PatientDischarged(
                    patient.Id,
                    doctor.Id,
                    discharge.InitialCode,
                    discharge.FinalCode,
                    discharge.TotalStayDuration,
                    discharge.PromotionCount,
                    discharge.DischargedAt);
            }

            // Pubblicazione dell'evento fuori dal lease delle risorse sanitarie.
            _eventSink.Publish(dischargedEvent);
        }
    }
}

