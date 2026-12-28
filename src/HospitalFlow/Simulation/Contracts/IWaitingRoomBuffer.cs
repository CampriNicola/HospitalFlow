using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Simulation.Models;

namespace HospitalFlow.Simulation.Contracts;

/// <summary>
/// Buffer asincrono a capacità limitata per la sala d'attesa.
/// Garantisce ammissione atomica, rispetto della capienza massima N e chiusura ordinata (drain).
/// </summary>
public interface IWaitingRoomBuffer
{
    /// <summary>
    /// Indica se la sala d'attesa è stata chiusa ai nuovi ingressi.
    /// </summary>
    bool IsCompleted { get; }

    /// <summary>
    /// Tenta di ammettere il paziente nella sala d'attesa rispettando la politica di overflow configurata.
    /// In modalità <c>ImmediateDiversion</c> dirotta immediatamente se la sala è piena;
    /// in modalità <c>Backpressure</c> attende in modo asincrono che si liberi un posto (o la chiusura/cancellazione).
    /// </summary>
    ValueTask<PatientAdmissionResult> AdmitAsync(Patient patient, CancellationToken cancellationToken);

    /// <summary>
    /// Estrae in modo asincrono e FIFO il prossimo paziente in sala d'attesa.
    /// Restituisce <see langword="null"/> quando il buffer è chiuso e completamente svuotato.
    /// </summary>
    ValueTask<Patient?> DequeueAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Segnala che non arriveranno nuovi pazienti e sblocca eventuali produttori/consumatori in attesa.
    /// Operazione idempotente.
    /// </summary>
    void Complete();

    /// <summary>
    /// Restituisce uno snapshot immutabile dello stato corrente e dei contatori della sala d'attesa.
    /// </summary>
    WaitingRoomSnapshot GetSnapshot();
}

