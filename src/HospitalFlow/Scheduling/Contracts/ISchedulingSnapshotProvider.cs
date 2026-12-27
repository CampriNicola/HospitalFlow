using HospitalFlow.Scheduling.Models;

namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Contratto in sola lettura (ISP) per ispezionare metriche e stato delle code
/// senza accoppiare Scheduling a Telemetry o Presentation.
/// </summary>
public interface ISchedulingSnapshotProvider
{
    /// <summary>
    /// Restituisce uno snapshot immutabile e consistente dello stato dello scheduler.
    /// </summary>
    SchedulingSnapshot GetSnapshot();
}

