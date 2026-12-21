using System;

namespace HospitalFlow.Domain.Shared.Events;

/// <summary>
/// Contratto comune per tutti i Domain Event immutabili di HospitalFlow.
/// </summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}

