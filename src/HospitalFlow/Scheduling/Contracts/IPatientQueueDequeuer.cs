using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Patients.Entities;

namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Contratto orientato al consumatore (ISP) per l'estrazione non bloccante e asincrona
/// del paziente con priorità effettiva più alta (FIFO a parità di urgenza).
/// </summary>
public interface IPatientQueueDequeuer
{
    /// <summary>
    /// Tenta di estrarre immediatamente il prossimo paziente senza attendere.
    /// Applica prima eventuali promozioni di aging dovute all'istante corrente.
    /// </summary>
    bool TryDequeue(out Patient? patient);

    /// <summary>
    /// Estrae in modo asincrono e non bloccante il prossimo paziente disponibile.
    /// Restituisce <see langword="null"/> quando lo scheduler è stato completato e svuotato.
    /// </summary>
    ValueTask<Patient?> DequeueAsync(CancellationToken cancellationToken);
}

