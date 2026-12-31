using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Metriche aggregate per un singolo codice di priorità di triage.
/// </summary>
public sealed record TriageCodeMetrics(
    TriageCode Code,
    int ArrivedCount,
    int DivertedCount,
    int DischargedByInitialCodeCount,
    int DischargedByFinalCodeCount,
    int PromotionsOutCount,
    int PromotionsInCount,
    WaitTimeStatistics QueueWaitTime,
    WaitTimeStatistics TotalStayTime);

