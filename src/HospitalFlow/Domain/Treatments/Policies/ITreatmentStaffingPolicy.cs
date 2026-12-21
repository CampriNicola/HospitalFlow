using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Treatments.Policies;

/// <summary>
/// Contratto puro per stabilire se un trattamento richiede la collaborazione
/// congiunta di medico e infermiere.
/// </summary>
public interface ITreatmentStaffingPolicy
{
    bool RequiresNurseAssistance(TriageCode effectiveCode);
}

