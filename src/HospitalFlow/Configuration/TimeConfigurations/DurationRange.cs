using System;

namespace HospitalFlow.Configuration;

/// <summary>
/// Intervallo immutabile di durate non negative (Min &lt;= Max).
/// </summary>
public sealed record DurationRange
{
    private readonly TimeSpan _min;
    private readonly TimeSpan _max;

    public DurationRange(TimeSpan min, TimeSpan max)
    {
        if (min < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(min),
                min,
                "La durata minima non può essere negativa.");
        }

        if (max < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(max),
                max,
                "La durata massima non può essere negativa.");
        }

        if (max < min)
        {
            throw new ArgumentException(
                "La durata massima non può essere inferiore alla durata minima.",
                nameof(max));
        }

        _min = min;
        _max = max;
    }

    public TimeSpan Min
    {
        get => _min;
        init
        {
            if (value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Min),
                    value,
                    "La durata minima non può essere negativa.");
            }

            _min = value;
        }
    }

    public TimeSpan Max
    {
        get => _max;
        init
        {
            if (value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Max),
                    value,
                    "La durata massima non può essere negativa.");
            }

            _max = value;
        }
    }

    /// <summary>
    /// Crea un intervallo degenere con durata fissa (Min == Max).
    /// </summary>
    public static DurationRange Fixed(TimeSpan duration) => new(duration, duration);

    /// <summary>
    /// Verifica la coerenza interna tra Min e Max (utile dopo espressioni <c>with</c>).
    /// </summary>
    public void Validate(string parameterName)
    {
        if (_min < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                _min,
                $"La durata minima di '{parameterName}' non può essere negativa.");
        }

        if (_max < _min)
        {
            throw new ArgumentException(
                $"La durata massima di '{parameterName}' ({_max}) non può essere inferiore alla minima ({_min}).",
                parameterName);
        }
    }
}

