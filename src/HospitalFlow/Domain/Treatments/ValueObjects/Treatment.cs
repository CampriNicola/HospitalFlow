using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.ValueObjects;

namespace HospitalFlow.Domain.Treatments.ValueObjects;

/// <summary>
/// Record immutabile di un trattamento medico (in corso o completato).
/// </summary>
public sealed record Treatment
{
    public Treatment(
        PatientId patientId,
        ResourceId doctorId,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt = null,
        ResourceId? assistingNurseId = null)
    {
        if (completedAt is not null && completedAt.Value < startedAt)
        {
            throw new ArgumentException(
                "L'istante di fine trattamento non può precedere l'istante di inizio.",
                nameof(completedAt));
        }

        PatientId = patientId;
        DoctorId = doctorId;
        StartedAt = startedAt;
        CompletedAt = completedAt;
        AssistingNurseId = assistingNurseId;
    }

    public PatientId PatientId { get; }

    public ResourceId DoctorId { get; }

    public ResourceId? AssistingNurseId { get; }

    public bool RequiresNurseAssistance => AssistingNurseId is not null;

    public DateTimeOffset StartedAt { get; }

    public DateTimeOffset? CompletedAt { get; }

    public bool IsCompleted => CompletedAt is not null;

    public TimeSpan? Duration => CompletedAt is null ? null : CompletedAt.Value - StartedAt;

    /// <summary>
    /// Restituisce una nuova istanza completata del trattamento verificando la coerenza temporale.
    /// </summary>
    public Treatment Complete(DateTimeOffset completedAt)
    {
        if (IsCompleted)
        {
            throw new InvalidOperationException("Il trattamento risulta già completato.");
        }

        if (completedAt < StartedAt)
        {
            throw new ArgumentException(
                "L'istante di fine trattamento non può precedere l'istante di inizio.",
                nameof(completedAt));
        }

        return new Treatment(PatientId, DoctorId, StartedAt, completedAt, AssistingNurseId);
    }
}
