using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Scheduling.Models;

namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Contratto orientato al produttore (ISP) per l'inserimento di pazienti in coda medica
/// al termine del triage.
/// </summary>
public interface IPatientQueueEnqueuer
{
    /// <summary>
    /// Accoda un paziente già nello stato <c>InMedicalQueue</c>.
    /// Solleva <see cref="Exceptions.SchedulingException"/> se la coda è chiusa,
    /// il paziente è duplicato o il suo stato non è valido.
    /// </summary>
    void Enqueue(Patient patient, DateTimeOffset enqueuedAt);

    /// <summary>
    /// Tenta di accodare un paziente restituendo un esito esplicito senza sollevare eccezioni
    /// nei casi di coda chiusa, duplicato o stato non valido.
    /// </summary>
    EnqueueResult TryEnqueue(Patient patient, DateTimeOffset enqueuedAt);
}

