using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Contracts;

/// <summary>
/// Contratto di sola lettura (ISP) per ottenere uno snapshot immutabile delle metriche
/// e il report finale di fine giornata, senza esporre dettagli di aggregazione o formattazione.
/// </summary>
public interface ITelemetryReportProvider
{
    /// <summary>
    /// Restituisce uno snapshot coerente e immutabile dei dati raccolti fino all'istante corrente.
    /// </summary>
    DailyReport GetReport();
}

