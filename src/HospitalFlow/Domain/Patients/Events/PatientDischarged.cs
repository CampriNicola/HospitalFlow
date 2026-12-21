using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Patients.Events;

/// <summary>
/// Evento emesso quando un paziente completa il trattamento e viene dimesso.
/// </summary>
public sealed record PatientDischarged(
    PatientId PatientId,
    ResourceId DoctorId,
    TriageCode InitialCode,
    TriageCode FinalCode,
    TimeSpan TotalStayDuration,
    int PromotionCount,
    DateTimeOffset OccurredAt) : IDomainEvent;

