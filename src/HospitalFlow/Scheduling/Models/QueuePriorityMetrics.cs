using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Scheduling.Models;

/// <summary>
/// Metriche immutabili relative alla coda di uno specifico codice di priorità.
/// </summary>
public sealed record QueuePriorityMetrics(
    TriageCode Code,
    int CurrentCount,
    int MaxLengthObserved,
    long TotalEnqueued,
    long TotalDequeued,
    long PromotedInCount,
    long PromotedOutCount);

