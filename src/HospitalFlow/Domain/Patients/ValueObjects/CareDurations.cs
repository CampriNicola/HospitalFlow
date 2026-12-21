using System;

namespace HospitalFlow.Domain.Patients.ValueObjects;

/// <summary>
/// Durate stimate non negative per triage e visita/trattamento di un paziente.
/// </summary>
public readonly record struct CareDurations
{
    public CareDurations(TimeSpan triageDuration, TimeSpan treatmentDuration)
    {
        if (triageDuration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(triageDuration),
                triageDuration,
                "La durata stimata del triage non può essere negativa.");
        }

        if (treatmentDuration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(treatmentDuration),
                treatmentDuration,
                "La durata stimata del trattamento non può essere negativa.");
        }

        TriageDuration = triageDuration;
        TreatmentDuration = treatmentDuration;
    }

    public TimeSpan TriageDuration { get; }

    public TimeSpan TreatmentDuration { get; }
}

