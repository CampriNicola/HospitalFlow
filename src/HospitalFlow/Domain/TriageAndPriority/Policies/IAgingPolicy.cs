using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.Policies;

/// <summary>
/// Contratto puro per la regola anti-starvation (aging) di promozione della priorità.
/// </summary>
public interface IAgingPolicy
{
    /// <summary>
    /// Restituisce la soglia massima di attesa per il codice indicato, se prevista.
    /// </summary>
    TimeSpan? GetThresholdFor(TriageCode code);

    /// <summary>
    /// Valuta se il paziente deve essere promosso di priorità all'istante indicato.
    /// Restituisce il nuovo codice oppure <see langword="null"/> se non idoneo.
    /// </summary>
    TriageCode? EvaluatePromotion(Patient patient, DateTimeOffset currentTime);
}

