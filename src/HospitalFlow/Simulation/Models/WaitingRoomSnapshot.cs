using System;

namespace HospitalFlow.Simulation.Models;

/// <summary>
/// Snapshot immutabile dello stato della sala d'attesa.
/// </summary>
public sealed record WaitingRoomSnapshot(
    int Capacity,
    int CurrentOccupancy,
    int MaxOccupancyObserved,
    long TotalAdmitted,
    long TotalDiverted,
    long TotalReleased,
    int WaitingProducers,
    int WaitingConsumers,
    bool IsCompleted,
    DateTimeOffset CapturedAt);

