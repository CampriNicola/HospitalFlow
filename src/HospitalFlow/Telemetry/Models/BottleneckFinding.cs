namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Tipologia di anomalia o collo di bottiglia rilevata dall'analisi diagnostica pura.
/// </summary>
public enum BottleneckType
{
    WaitingRoomSaturation = 0,
    HighDiversionRate = 1,
    NurseTriageSaturation = 2,
    DoctorTreatmentSaturation = 3,
    StarvationRisk = 4,
    ConservationInvariantViolation = 5
}

/// <summary>
/// Livello di severità di una segnalazione diagnostica.
/// </summary>
public enum BottleneckSeverity
{
    Info = 0,
    Warning = 1,
    Critical = 2
}

/// <summary>
/// Segnalazione diagnostica strutturata priva di formattazione testuale per l'output.
/// </summary>
public sealed record BottleneckFinding(
    BottleneckType Type,
    BottleneckSeverity Severity,
    double ObservedValue,
    double ThresholdValue);

