using HospitalFlow.Domain.Shared.Events;

namespace HospitalFlow.Simulation.Contracts;

/// <summary>
/// Contratto non bloccante (ISP/DIP) per pubblicare i Domain Event generati dalla pipeline
/// verso la telemetria senza creare accoppiamento verso <c>Presentation</c>.
/// </summary>
public interface IDomainEventSink
{
    /// <summary>
    /// Pubblica un evento di dominio immutabile.
    /// Deve essere non bloccante e thread-safe: viene invocato sempre fuori dai lock critici.
    /// </summary>
    void Publish(IDomainEvent domainEvent);
}

