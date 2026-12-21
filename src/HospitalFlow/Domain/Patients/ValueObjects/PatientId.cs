using System;

namespace HospitalFlow.Domain.Patients.ValueObjects;

/// <summary>
/// Identificativo univoco e immutabile di un paziente.
/// </summary>
public readonly record struct PatientId
{
    public PatientId(int value)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "L'identificativo del paziente deve essere strettamente positivo.");
        }

        Value = value;
    }

    public int Value { get; }

    public override string ToString() => $"P-{Value:D4}";
}

