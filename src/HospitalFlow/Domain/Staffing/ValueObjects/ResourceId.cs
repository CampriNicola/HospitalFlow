using System;

namespace HospitalFlow.Domain.Staffing.ValueObjects;

/// <summary>
/// Identificativo univoco e immutabile di una risorsa sanitaria (infermiere o medico).
/// </summary>
public readonly record struct ResourceId
{
    public ResourceId(int value)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "L'identificativo della risorsa deve essere strettamente positivo.");
        }

        Value = value;
    }

    public int Value { get; }

    public override string ToString() => $"R-{Value:D3}";
}

