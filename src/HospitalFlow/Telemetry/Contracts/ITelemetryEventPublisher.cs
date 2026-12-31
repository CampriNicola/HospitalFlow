using HospitalFlow.Domain.Shared.Events;

namespace HospitalFlow.Telemetry.Contracts;

/// <summary>
/// Contratto non bloccante (ISP/DIP) per inviare Domain Event alla telemetria.
/// Può essere invocato in sicurezza da più thread produttori o worker concorrenti.
/// </summary>
public interface ITelemetryEventPublisher
{
    /// <summary>
    /// Accoda un evento di dominio in modo non bloccante per l'aggregazione asincrona.
    /// </summary>
    /// <returns><see langword="true"/> se l'evento è stato accettato; <see langword="false"/> se il canale è stato chiuso.</returns>
    bool TryPublish(IDomainEvent domainEvent);
}

