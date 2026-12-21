using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Treatments.Policies;

/// <summary>
/// Modalità predefinita a stadi disaccoppiati: il trattamento coinvolge esclusivamente il medico.
/// </summary>
public sealed class DoctorOnlyStaffingPolicy : ITreatmentStaffingPolicy
{
    public bool RequiresNurseAssistance(TriageCode effectiveCode) => false;
}

