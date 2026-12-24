using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Configuration;

/// <summary>
/// Distribuzione di probabilità configurabile per i 5 codici di triage.
/// </summary>
public sealed record TriageCodeDistribution
{
    private const double ProbabilitySumTolerance = 1e-6;
    private readonly IReadOnlyDictionary<TriageCode, double> _probabilities;

    public TriageCodeDistribution(IReadOnlyDictionary<TriageCode, double> probabilities)
    {
        ArgumentNullException.ThrowIfNull(probabilities);
        _probabilities = CopyAndValidate(probabilities, nameof(probabilities));
    }

    public IReadOnlyDictionary<TriageCode, double> Probabilities
    {
        get => _probabilities;
        init => _probabilities = CopyAndValidate(value ?? throw new ArgumentNullException(nameof(Probabilities)), nameof(Probabilities));
    }

    public double GetProbability(TriageCode code) => _probabilities[code];

    public static TriageCodeDistribution Default { get; } = new(
        new Dictionary<TriageCode, double>
        {
            [TriageCode.White] = 0.25,
            [TriageCode.Green] = 0.35,
            [TriageCode.LightBlue] = 0.20,
            [TriageCode.Orange] = 0.14,
            [TriageCode.Red] = 0.06
        });

    public void Validate()
    {
        _ = CopyAndValidate(_probabilities, nameof(Probabilities));
    }

    private static ReadOnlyDictionary<TriageCode, double> CopyAndValidate(
        IReadOnlyDictionary<TriageCode, double> probabilities,
        string paramName)
    {
        var copy = new Dictionary<TriageCode, double>();
        var sum = 0.0;

        foreach (var (code, probability) in probabilities)
        {
            if (!Enum.IsDefined(code))
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    code,
                    $"Codice di triage non valido nella distribuzione: {code}.");
            }

            if (double.IsNaN(probability) || double.IsInfinity(probability) || probability < 0.0 || probability > 1.0)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    probability,
                    $"La probabilità per il codice {code} deve essere compresa tra 0 e 1.");
            }

            copy[code] = probability;
            sum += probability;
        }

        foreach (var code in Enum.GetValues<TriageCode>())
        {
            if (!copy.ContainsKey(code))
            {
                throw new ArgumentException(
                    $"Manca la probabilità obbligatoria per il codice {code}.",
                    paramName);
            }
        }

        if (Math.Abs(sum - 1.0) > ProbabilitySumTolerance)
        {
            throw new ArgumentException(
                $"La somma delle probabilità dei codici di triage deve essere pari a 1.0 (valore attuale: {sum:F6}).",
                paramName);
        }

        return new ReadOnlyDictionary<TriageCode, double>(copy);
    }
}

