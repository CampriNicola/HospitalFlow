using System;
using System.Collections.Generic;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Scheduling.Models;

/// <summary>
/// Snapshot immutabile in sola lettura dello stato corrente e storico dello scheduler.
/// Consumabile in modo thread-safe da Telemetry e Presentation senza esporre lock o stato interno.
/// </summary>
public sealed record SchedulingSnapshot(
    int CurrentCount,
    int MaxTotalLengthObserved,
    long TotalEnqueued,
    long TotalDequeued,
    long TotalPromotions,
    int WaitingConsumers,
    bool IsCompleted,
    DateTimeOffset CapturedAt,
    IReadOnlyDictionary<TriageCode, QueuePriorityMetrics> ByPriority);

