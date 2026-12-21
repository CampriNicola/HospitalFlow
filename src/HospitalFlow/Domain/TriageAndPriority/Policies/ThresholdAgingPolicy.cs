using System;
using System.Collections.Generic;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.Policies;

/// <summary>
/// Politica di aging a soglia: promuove un paziente al livello immediatamente superiore
/// quando supera il tempo massimo di attesa nella coda medica per il proprio codice effettivo.
/// </summary>
public sealed class ThresholdAgingPolicy : IAgingPolicy
{
    private readonly Dictionary<TriageCode, TimeSpan> _thresholds;

    public ThresholdAgingPolicy(IReadOnlyDictionary<TriageCode, TimeSpan> thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);

        _thresholds = new Dictionary<TriageCode, TimeSpan>();

        foreach (var (code, threshold) in thresholds)
        {
            if (code == TriageCode.Red)
            {
                throw new ArgumentException(
                    "Non è possibile configurare una soglia di promozione per il codice massimo (Red).",
                    nameof(thresholds));
            }

            if (threshold <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(thresholds),
                    threshold,
                    $"La soglia di aging per il codice {code} deve essere strettamente positiva.");
            }

            _thresholds[code] = threshold;
        }

        foreach (var code in Enum.GetValues<TriageCode>())
        {
            if (code != TriageCode.Red && !_thresholds.ContainsKey(code))
            {
                throw new ArgumentException(
                    $"Manca la soglia di aging obbligatoria per il codice {code}.",
                    nameof(thresholds));
            }
        }
    }

    public TimeSpan? GetThresholdFor(TriageCode code) =>
        _thresholds.TryGetValue(code, out var threshold) ? threshold : null;

    public TriageCode? EvaluatePromotion(Patient patient, DateTimeOffset currentTime)
    {
        ArgumentNullException.ThrowIfNull(patient);

        if (patient.Status != PatientStatus.InMedicalQueue || patient.LastPriorityUpdatedAt is null)
        {
            return null;
        }

        if (!patient.EffectiveCode.TryGetNextHigher(out var nextCode))
        {
            return null;
        }

        if (!_thresholds.TryGetValue(patient.EffectiveCode, out var threshold))
        {
            return null;
        }

        var waitingSinceUpdate = currentTime - patient.LastPriorityUpdatedAt.Value;
        return waitingSinceUpdate >= threshold ? nextCode : null;
    }
}

