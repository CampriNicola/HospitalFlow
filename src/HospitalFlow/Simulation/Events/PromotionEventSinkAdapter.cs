using System;
using HospitalFlow.Domain.TriageAndPriority.Events;
using HospitalFlow.Scheduling.Contracts;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Events;

/// <summary>
/// Adattatore che inoltra le notifiche di promozione da aging dello scheduler
/// al sink comune dei Domain Event della simulazione.
/// </summary>
public sealed class PromotionEventSinkAdapter : IPriorityPromotionSink
{
    private readonly IDomainEventSink _eventSink;

    public PromotionEventSinkAdapter(IDomainEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(eventSink);
        _eventSink = eventSink;
    }

    public void OnPriorityPromoted(PatientPriorityPromoted promotion)
    {
        ArgumentNullException.ThrowIfNull(promotion);
        _eventSink.Publish(promotion);
    }
}

