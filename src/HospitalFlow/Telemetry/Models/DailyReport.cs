using System;
using System.Collections.Generic;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Report finale immutabile e unificato di fine giornata prodotto dal layer <c>Telemetry</c>.
/// Contiene esclusivamente dati strutturati, metriche aggregate e segnalazioni diagnostiche pure,
/// senza alcuna formattazione o logica di presentazione.
/// </summary>
public sealed record DailyReport(
    DateTimeOffset? FirstEventAt,
    DateTimeOffset? LastEventAt,
    TimeSpan ObservedDuration,
    long ProcessedEventCount,
    VolumeMetrics Volumes,
    IReadOnlyDictionary<TriageCode, TriageCodeMetrics> MetricsByCode,
    StarvationMetrics Starvation,
    ResourceEfficiencyMetrics ResourceEfficiency,
    IReadOnlyList<BottleneckFinding> Diagnostics);

