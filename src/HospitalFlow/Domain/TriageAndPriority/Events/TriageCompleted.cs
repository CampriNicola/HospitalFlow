using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.Events;

/// <summary>
/// Evento emesso al completamento del triage da parte di un infermiere.
/// </summary>
public sealed record TriageCompleted(
    PatientId PatientId,
    ResourceId NurseId,
    TriageCode InitialCode,
    TriageCode AssignedCode,
    TimeSpan Duration,
    DateTimeOffset OccurredAt) : IDomainEvent;

