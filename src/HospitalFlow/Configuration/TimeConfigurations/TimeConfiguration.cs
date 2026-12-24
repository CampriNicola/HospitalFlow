using System;

namespace HospitalFlow.Configuration;

/// <summary>
/// Tempi configurabili della simulazione: durata della giornata, scala temporale,
/// intervallo di emissione dei pazienti, durata del triage e durata della terapia/trattamento.
/// </summary>
public sealed record TimeConfiguration
{
    private readonly TimeSpan _simulationDuration;
    private readonly double _timeScale;
    private readonly DurationRange _arrivalInterval;
    private readonly DurationRange _triageDuration;
    private readonly DurationRange _treatmentDuration;

    public TimeConfiguration(
        TimeSpan simulationDuration,
        double timeScale,
        DurationRange arrivalInterval,
        DurationRange triageDuration,
        DurationRange treatmentDuration)
    {
        if (simulationDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(simulationDuration),
                simulationDuration,
                "La durata della simulazione deve essere strettamente positiva.");
        }

        if (double.IsNaN(timeScale) || double.IsInfinity(timeScale) || timeScale <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeScale),
                timeScale,
                "La scala temporale deve essere un numero finito strettamente positivo.");
        }

        ArgumentNullException.ThrowIfNull(arrivalInterval);
        ArgumentNullException.ThrowIfNull(triageDuration);
        ArgumentNullException.ThrowIfNull(treatmentDuration);

        arrivalInterval.Validate(nameof(arrivalInterval));
        triageDuration.Validate(nameof(triageDuration));
        treatmentDuration.Validate(nameof(treatmentDuration));

        _simulationDuration = simulationDuration;
        _timeScale = timeScale;
        _arrivalInterval = arrivalInterval;
        _triageDuration = triageDuration;
        _treatmentDuration = treatmentDuration;
    }

    /// <summary>
    /// Durata complessiva simulata della giornata (es. 8 ore).
    /// </summary>
    public TimeSpan SimulationDuration
    {
        get => _simulationDuration;
        init
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(SimulationDuration),
                    value,
                    "La durata della simulazione deve essere strettamente positiva.");
            }

            _simulationDuration = value;
        }
    }

    /// <summary>
    /// Fattore di accelerazione della simulazione rispetto al tempo reale (es. 60 = 1 ora simulata in 1 minuto reale).
    /// </summary>
    public double TimeScale
    {
        get => _timeScale;
        init
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(TimeScale),
                    value,
                    "La scala temporale deve essere un numero finito strettamente positivo.");
            }

            _timeScale = value;
        }
    }

    /// <summary>
    /// Intervallo di emissione tra arrivi consecutivi generati da un produttore.
    /// </summary>
    public DurationRange ArrivalInterval
    {
        get => _arrivalInterval;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate(nameof(ArrivalInterval));
            _arrivalInterval = value;
        }
    }

    /// <summary>
    /// Intervallo stimato di durata della fase di triage eseguita da un infermiere.
    /// </summary>
    public DurationRange TriageDuration
    {
        get => _triageDuration;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate(nameof(TriageDuration));
            _triageDuration = value;
        }
    }

    /// <summary>
    /// Intervallo stimato di durata della terapia/visita medica.
    /// </summary>
    public DurationRange TreatmentDuration
    {
        get => _treatmentDuration;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate(nameof(TreatmentDuration));
            _treatmentDuration = value;
        }
    }

    public static TimeConfiguration Default { get; } = new(
        simulationDuration: TimeSpan.FromHours(8),
        timeScale: 120.0,
        arrivalInterval: new DurationRange(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(6)),
        triageDuration: new DurationRange(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(4)),
        treatmentDuration: new DurationRange(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)));

    /// <summary>
    /// Converte una durata simulata nella corrispondente durata reale secondo <see cref="TimeScale"/>.
    /// </summary>
    public TimeSpan ToRealDuration(TimeSpan simulatedDuration)
    {
        if (simulatedDuration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(simulatedDuration),
                simulatedDuration,
                "La durata simulata non può essere negativa.");
        }

        return TimeSpan.FromTicks((long)Math.Round(simulatedDuration.Ticks / _timeScale));
    }

    public void Validate()
    {
        if (_simulationDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SimulationDuration),
                _simulationDuration,
                "La durata della simulazione deve essere strettamente positiva.");
        }

        if (double.IsNaN(_timeScale) || double.IsInfinity(_timeScale) || _timeScale <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TimeScale),
                _timeScale,
                "La scala temporale deve essere un numero finito strettamente positivo.");
        }

        _arrivalInterval.Validate(nameof(ArrivalInterval));
        _triageDuration.Validate(nameof(TriageDuration));
        _treatmentDuration.Validate(nameof(TreatmentDuration));
    }
}

