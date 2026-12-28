using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Events;

/// <summary>
/// Implementazione nulla e thread-safe di <see cref="IDomainEventSink"/>
/// usata come default quando nessun sottoscrittore di telemetria è collegato.
/// </summary>
public sealed class NoOpDomainEventSink : IDomainEventSink
{
    public static NoOpDomainEventSink Instance { get; } = new();

    private NoOpDomainEventSink()
    {
    }

    public void Publish(IDomainEvent domainEvent)
    {
        // Intenzionalmente vuoto.
    }
}

