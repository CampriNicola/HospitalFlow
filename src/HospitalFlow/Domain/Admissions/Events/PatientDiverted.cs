using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Admissions.Events;

/// <summary>
/// Evento emesso quando un paziente viene dirottato verso un'altra struttura per sala piena.
/// </summary>
public sealed record PatientDiverted(
    PatientId PatientId,
    TriageCode InitialCode,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

