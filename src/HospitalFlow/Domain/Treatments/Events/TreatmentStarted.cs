using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Treatments.Events;

/// <summary>
/// Evento emesso quando un medico avvia il trattamento di un paziente.
/// </summary>
public sealed record TreatmentStarted(
    PatientId PatientId,
    ResourceId DoctorId,
    TriageCode EffectiveCode,
    TimeSpan QueueWaitDuration,
    DateTimeOffset OccurredAt,
    ResourceId? AssistingNurseId = null) : IDomainEvent;

