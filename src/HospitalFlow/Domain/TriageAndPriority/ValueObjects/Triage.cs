using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.ValueObjects;

/// <summary>
/// Record immutabile del triage completato su un paziente da un infermiere.
/// </summary>
public sealed record Triage
{
    public Triage(
        PatientId patientId,
        ResourceId nurseId,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        TriageCode assignedCode)
    {
        if (completedAt < startedAt)
        {
            throw new ArgumentException(
                "L'istante di fine triage non può precedere l'istante di inizio.",
                nameof(completedAt));
        }

        PatientId = patientId;
        NurseId = nurseId;
        StartedAt = startedAt;
        CompletedAt = completedAt;
        AssignedCode = assignedCode;
    }

    public PatientId PatientId { get; }

    public ResourceId NurseId { get; }

    public DateTimeOffset StartedAt { get; }

    public DateTimeOffset CompletedAt { get; }

    public TriageCode AssignedCode { get; }

    public TimeSpan Duration => CompletedAt - StartedAt;
}

