namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Volumi aggregati di pazienti e verifica dell'invariante fondamentale di conservazione.
/// </summary>
public sealed record VolumeMetrics(
    int GeneratedCount,
    int AdmittedCount,
    int DischargedCount,
    int DivertedCount,
    int RemainingCount,
    int ArrivedUnprocessedRemaining,
    int InWaitingRoomRemaining,
    int InMedicalQueueRemaining,
    int InTreatmentRemaining)
{
    /// <summary>
    /// Verifica l'invariante di correttezza:
    /// <c>Generated == Discharged + Diverted + Remaining</c>.
    /// </summary>
    public bool IsConservationInvariantSatisfied =>
        GeneratedCount == DischargedCount + DivertedCount + RemainingCount;
}

