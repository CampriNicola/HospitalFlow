using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Scheduling.Models;

/// <summary>
/// Elemento interno della coda di priorità che abbina al paziente
/// il numero di sequenza FIFO monotono e l'istante di ingresso nella coda corrente.
/// </summary>
public sealed record QueuedPatient(
    Patient Patient,
    long SequenceNumber,
    DateTimeOffset EnqueuedAt,
    TriageCode PriorityAtEnqueue);

