using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using HospitalFlow.Domain.TriageAndPriority.Policies;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Configuration;

/// <summary>
/// Parametri immutabili per il meccanismo anti-starvation (aging) sulle code di priorità.
/// </summary>
public sealed record AgingConfiguration
{
    private readonly IReadOnlyDictionary<TriageCode, TimeSpan> _thresholds;
    private readonly TimeSpan _checkInterval;

    public AgingConfiguration(
        bool isEnabled,
        IReadOnlyDictionary<TriageCode, TimeSpan> thresholds,
        TimeSpan checkInterval)
    {
        ArgumentNullException.ThrowIfNull(thresholds);

        if (checkInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(checkInterval),
                checkInterval,
                "L'intervallo di controllo dell'aging deve essere strettamente positivo.");
        }

        IsEnabled = isEnabled;
        _thresholds = CopyAndValidateThresholds(thresholds, nameof(thresholds));
        _checkInterval = checkInterval;
    }

    public bool IsEnabled { get; init; }

    public IReadOnlyDictionary<TriageCode, TimeSpan> Thresholds
    {
        get => _thresholds;
        init => _thresholds = CopyAndValidateThresholds(value ?? throw new ArgumentNullException(nameof(Thresholds)), nameof(Thresholds));
    }

    public TimeSpan CheckInterval
    {
        get => _checkInterval;
        init
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(CheckInterval),
                    value,
                    "L'intervallo di controllo dell'aging deve essere strettamente positivo.");
            }

            _checkInterval = value;
        }
    }

    public static AgingConfiguration Default { get; } = new(
        isEnabled: true,
        thresholds: new Dictionary<TriageCode, TimeSpan>
        {
            [TriageCode.White] = TimeSpan.FromMinutes(30),
            [TriageCode.Green] = TimeSpan.FromMinutes(20),
            [TriageCode.LightBlue] = TimeSpan.FromMinutes(12),
            [TriageCode.Orange] = TimeSpan.FromMinutes(6)
        },
        checkInterval: TimeSpan.FromSeconds(15));

    public void Validate()
    {
        if (_checkInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(CheckInterval),
                _checkInterval,
                "L'intervallo di controllo dell'aging deve essere strettamente positivo.");
        }

        _ = CopyAndValidateThresholds(_thresholds, nameof(Thresholds));
    }

    /// <summary>
    /// Costruisce la politica pura di dominio corrispondente oppure restituisce <see langword="null"/>
    /// quando l'aging è disabilitato.
    /// </summary>
    public IAgingPolicy? CreatePolicy() =>
        IsEnabled ? new ThresholdAgingPolicy(_thresholds) : null;

    private static ReadOnlyDictionary<TriageCode, TimeSpan> CopyAndValidateThresholds(
        IReadOnlyDictionary<TriageCode, TimeSpan> thresholds,
        string paramName)
    {
        var copy = new Dictionary<TriageCode, TimeSpan>();

        foreach (var (code, threshold) in thresholds)
        {
            if (!Enum.IsDefined(code))
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    code,
                    $"Codice di triage non valido nella configurazione di aging: {code}.");
            }

            if (code == TriageCode.Red)
            {
                throw new ArgumentException(
                    "Non è possibile configurare una soglia di promozione per il codice massimo (Red).",
                    paramName);
            }

            if (threshold <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    threshold,
                    $"La soglia di aging per il codice {code} deve essere strettamente positiva.");
            }

            copy[code] = threshold;
        }

        foreach (var code in Enum.GetValues<TriageCode>())
        {
            if (code != TriageCode.Red && !copy.ContainsKey(code))
            {
                throw new ArgumentException(
                    $"Manca la soglia di aging obbligatoria per il codice {code}.",
                    paramName);
            }
        }

        return new ReadOnlyDictionary<TriageCode, TimeSpan>(copy);
    }
}

