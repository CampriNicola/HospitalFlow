namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Indicatori di equità (fairness) e di potenziale starvation del sistema.
/// </summary>
public sealed record StarvationMetrics(
    int TotalAgingPromotions,
    int DistinctPromotedPatients,
    int CriticalWaitThresholdExceedances,
    int UnservedPatientsAtEnd);

