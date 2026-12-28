using System;
using HospitalFlow.Scheduling.Models;

namespace HospitalFlow.Simulation.Models;

/// <summary>
/// Riepilogo immutabile restituito al termine di una esecuzione della simulazione.
/// Verifica esplicitamente l'invariante fondamentale:
/// <c>Generated == Discharged + Diverted + Remaining</c>.
/// </summary>
public sealed record SimulationRunResult(
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    TimeSpan RealElapsed,
    bool WasCancelled,
    int GeneratedCount,
    int AdmittedCount,
    int DivertedCount,
    int DischargedCount,
    int RemainingCount,
    int InWaitingRoomRemaining,
    int InTriageRemaining,
    int InMedicalQueueRemaining,
    int InTreatmentRemaining,
    WaitingRoomSnapshot WaitingRoomSnapshot,
    SchedulingSnapshot SchedulingSnapshot)
{
    public TimeSpan SimulatedElapsed => CompletedAt - StartedAt;

    public bool ConservationInvariantHolds =>
        GeneratedCount == DischargedCount + DivertedCount + RemainingCount;
}

