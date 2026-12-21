using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Exceptions;
using HospitalFlow.Domain.Staffing.ValueObjects;

namespace HospitalFlow.Domain.Staffing.Entities;

/// <summary>
/// Classe base astratta per le risorse sanitarie a disponibilità limitata (infermieri e medici).
/// Traccia stato operativo, paziente assegnato e tempi cumulativi di lavoro e inattività.
/// </summary>
public abstract class HealthcareStaff
{
    protected HealthcareStaff(ResourceId id, string name, DateTimeOffset availableSince)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Il nome della risorsa sanitaria non può essere vuoto.", nameof(name));
        }

        Id = id;
        Name = name;
        Status = ResourceStatus.Available;
        LastStateChangedAt = availableSince;
        TotalBusyTime = TimeSpan.Zero;
        TotalIdleTime = TimeSpan.Zero;
    }

    public ResourceId Id { get; }

    public string Name { get; }

    public ResourceStatus Status { get; private set; }

    public PatientId? AssignedPatientId { get; private set; }

    public DateTimeOffset LastStateChangedAt { get; private set; }

    public TimeSpan TotalBusyTime { get; private set; }

    public TimeSpan TotalIdleTime { get; private set; }

    public int CompletedAssignments { get; private set; }

    public bool IsAvailable => Status == ResourceStatus.Available;

    public TimeSpan GetTotalBusyTime(DateTimeOffset asOf)
    {
        EnsureTimestampNotBeforeLastChange(asOf);
        return Status == ResourceStatus.Busy
            ? TotalBusyTime + (asOf - LastStateChangedAt)
            : TotalBusyTime;
    }

    public TimeSpan GetTotalIdleTime(DateTimeOffset asOf)
    {
        EnsureTimestampNotBeforeLastChange(asOf);
        return Status == ResourceStatus.Available
            ? TotalIdleTime + (asOf - LastStateChangedAt)
            : TotalIdleTime;
    }

    protected void EnsureCanAssign(DateTimeOffset startedAt)
    {
        if (Status != ResourceStatus.Available)
        {
            throw new DomainInvariantException(
                $"La risorsa {Id} ({Name}) è già occupata con il paziente {AssignedPatientId}.");
        }

        EnsureTimestampNotBeforeLastChange(startedAt);
    }

    protected void EnsureCanRelease(PatientId patientId, DateTimeOffset completedAt)
    {
        if (Status != ResourceStatus.Busy || AssignedPatientId != patientId)
        {
            throw new DomainInvariantException(
                $"La risorsa {Id} ({Name}) non risulta assegnata al paziente {patientId}.");
        }

        EnsureTimestampNotBeforeLastChange(completedAt);
    }

    protected void Assign(PatientId patientId, DateTimeOffset startedAt)
    {
        EnsureCanAssign(startedAt);

        TotalIdleTime += startedAt - LastStateChangedAt;
        AssignedPatientId = patientId;
        LastStateChangedAt = startedAt;
        Status = ResourceStatus.Busy;
    }

    protected void Release(PatientId patientId, DateTimeOffset completedAt)
    {
        EnsureCanRelease(patientId, completedAt);

        TotalBusyTime += completedAt - LastStateChangedAt;
        AssignedPatientId = null;
        LastStateChangedAt = completedAt;
        Status = ResourceStatus.Available;
        CompletedAssignments++;
    }

    private void EnsureTimestampNotBeforeLastChange(DateTimeOffset timestamp)
    {
        if (timestamp < LastStateChangedAt)
        {
            throw new DomainInvariantException(
                $"L'istante {timestamp:O} per la risorsa {Id} ({Name}) non può precedere l'ultimo cambio di stato ({LastStateChangedAt:O}).");
        }
    }
}

