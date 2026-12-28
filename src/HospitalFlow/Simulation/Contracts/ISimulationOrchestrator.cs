using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Simulation.Models;

namespace HospitalFlow.Simulation.Contracts;

/// <summary>
/// Orchestratore della pipeline asincrona di simulazione del pronto soccorso.
/// </summary>
public interface ISimulationOrchestrator
{
    /// <summary>
    /// Avvia la simulazione completa, gestisce il drain ordinato o l'arresto anticipato su cancellazione
    /// e restituisce un riepilogo immutabile finale con verifica dell'invariante di conservazione.
    /// </summary>
    Task<SimulationRunResult> RunAsync(CancellationToken cancellationToken = default);
}

