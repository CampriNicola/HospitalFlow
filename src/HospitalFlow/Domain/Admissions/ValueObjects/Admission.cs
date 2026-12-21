using System;
using HospitalFlow.Domain.Patients.ValueObjects;

namespace HospitalFlow.Domain.Admissions.ValueObjects;

/// <summary>
/// Esito della valutazione di ammissione di un paziente nella sala d'attesa.
/// </summary>
public enum AdmissionOutcome
{
    Admitted,
    Diverted,
    Wait
}

/// <summary>
/// Record immutabile che rappresenta il risultato della richiesta di ammissione.
/// </summary>
public sealed record Admission
{
    private Admission(
        PatientId patientId,
        AdmissionOutcome outcome,
        DateTimeOffset occurredAt,
        string? reason)
    {
        PatientId = patientId;
        Outcome = outcome;
        OccurredAt = occurredAt;
        Reason = reason;
    }

    public PatientId PatientId { get; }

    public AdmissionOutcome Outcome { get; }

    public DateTimeOffset OccurredAt { get; }

    public string? Reason { get; }

    public bool IsAdmitted => Outcome == AdmissionOutcome.Admitted;

    public bool IsWaiting => Outcome == AdmissionOutcome.Wait;

    public static Admission Admitted(PatientId patientId, DateTimeOffset occurredAt) =>
        new(patientId, AdmissionOutcome.Admitted, occurredAt, reason: null);

    public static Admission Diverted(PatientId patientId, DateTimeOffset occurredAt, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Specificare il motivo del dirottamento.", nameof(reason));
        }

        return new(patientId, AdmissionOutcome.Diverted, occurredAt, reason);
    }

    public static Admission Waiting(PatientId patientId, DateTimeOffset occurredAt, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Specificare il motivo dell'attesa.", nameof(reason));
        }

        return new(patientId, AdmissionOutcome.Wait, occurredAt, reason);
    }
}

