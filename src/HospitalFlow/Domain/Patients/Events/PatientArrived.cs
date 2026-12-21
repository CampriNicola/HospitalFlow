using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Patients.Events;

/// <summary>
/// Evento emesso quando un nuovo paziente arriva al pronto soccorso.
/// </summary>
public sealed record PatientArrived(
    PatientId PatientId,
    TriageCode InitialCode,
    CareDurations EstimatedDurations,
    DateTimeOffset OccurredAt) : IDomainEvent;

