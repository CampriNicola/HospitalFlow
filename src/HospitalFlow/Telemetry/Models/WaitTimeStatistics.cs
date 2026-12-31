using System;

namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Value Object immutabile che descrive le statistiche temporali raccolte su un insieme di campioni.
/// Tutte le grandezze sono garantite non negative e con <c>Min &lt;= Mean &lt;= Max</c> quando <see cref="SampleCount"/> &gt; 0.
/// </summary>
public readonly record struct WaitTimeStatistics(
    int SampleCount,
    TimeSpan Min,
    TimeSpan Mean,
    TimeSpan Max,
    TimeSpan P95)
{
    /// <summary>
    /// Statistica vuota usata quando non sono disponibili campioni.
    /// </summary>
    public static WaitTimeStatistics Empty { get; } = new(
        SampleCount: 0,
        Min: TimeSpan.Zero,
        Mean: TimeSpan.Zero,
        Max: TimeSpan.Zero,
        P95: TimeSpan.Zero);
}

