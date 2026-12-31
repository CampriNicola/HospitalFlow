using System.Threading;
using System.Threading.Tasks;

namespace HospitalFlow.Telemetry.Contracts;

/// <summary>
/// Contratto per gestire il ciclo di vita dell'aggregatore asincrono di telemetria (ISP).
/// </summary>
public interface ITelemetryLifecycle
{
    /// <summary>
    /// Avvia il task consumatore in background che elabora gli eventi in coda.
    /// </summary>
    void Start(CancellationToken cancellationToken = default);

    /// <summary>
    /// Segnala che non verranno pubblicati nuovi eventi e attende lo smaltimento completo
    /// di tutti gli eventi già presenti nel canale.
    /// </summary>
    Task CompleteAndDrainAsync(CancellationToken cancellationToken = default);
}

