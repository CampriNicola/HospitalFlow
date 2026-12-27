using HospitalFlow.Domain.TriageAndPriority.Events;

namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Destinatario opzionale (DIP) delle notifiche di promozione da aging.
/// Viene sempre invocato fuori da ogni sezione critica per evitare priority inversion e deadlock.
/// </summary>
public interface IPriorityPromotionSink
{
    void OnPriorityPromoted(PatientPriorityPromoted promotion);
}

