using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.Events;

/// <summary>
/// Evento emesso quando la priorità di un paziente viene promossa per meccanismo di aging.
/// </summary>
public sealed record PatientPriorityPromoted(
    PatientId PatientId,
    TriageCode FromCode,
    TriageCode ToCode,
    int PromotionCount,
    DateTimeOffset OccurredAt) : IDomainEvent;

