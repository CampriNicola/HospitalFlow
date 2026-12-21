using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Events;

namespace HospitalFlow.Domain.Admissions.Events;

/// <summary>
/// Evento emesso quando un paziente viene ammesso nella sala d'attesa.
/// </summary>
public sealed record PatientAdmitted(
    PatientId PatientId,
    int CurrentOccupancy,
    int Capacity,
    DateTimeOffset OccurredAt) : IDomainEvent;

