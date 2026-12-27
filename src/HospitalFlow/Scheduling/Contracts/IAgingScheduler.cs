using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.TriageAndPriority.Events;

namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Contratto dedicato (ISP) alla valutazione e applicazione del meccanismo
/// anti-starvation (aging) sui pazienti attualmente in coda.
/// </summary>
public interface IAgingScheduler
{
    /// <summary>
    /// Valuta tutti i pazienti in attesa all'istante specificato e promuove
    /// quelli che hanno raggiunto la soglia di attesa del proprio codice.
    /// </summary>
    IReadOnlyList<PatientPriorityPromoted> ApplyAging(DateTimeOffset currentTime);

    /// <summary>
    /// Esegue il ciclo asincrono periodico di controllo dell'aging fino alla cancellazione
    /// o al completamento e svuotamento dello scheduler.
    /// </summary>
    Task RunAgingLoopAsync(CancellationToken cancellationToken);
}

