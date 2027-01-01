using HospitalFlow.Domain.Shared.Events;

namespace HospitalFlow.Presentation.Contracts;

/// <summary>
/// Contratto non bloccante (ISP) per inviare Domain Event al log streaming su console.
/// </summary>
public interface IEventLogPresenter
{
    /// <summary>
    /// Accoda un evento per la stampa asincrona senza bloccare il worker chiamante.
    /// </summary>
    bool TryPresentEvent(IDomainEvent domainEvent);
}

