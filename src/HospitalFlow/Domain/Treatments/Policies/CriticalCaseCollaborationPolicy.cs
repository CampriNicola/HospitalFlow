using System;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Treatments.Policies;

/// <summary>
/// Modalità opzionale di collaborazione: richiede l'affiancamento di un infermiere
/// al medico per i pazienti con codice di urgenza pari o superiore alla soglia configurata
/// (di default <see cref="TriageCode.Red"/>).
/// </summary>
public sealed class CriticalCaseCollaborationPolicy : ITreatmentStaffingPolicy
{
    public CriticalCaseCollaborationPolicy(TriageCode minimumCodeRequiringNurse = TriageCode.Red)
    {
        if (!Enum.IsDefined(minimumCodeRequiringNurse))
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumCodeRequiringNurse),
                minimumCodeRequiringNurse,
                "Codice di triage minimo non valido.");
        }

        MinimumCodeRequiringNurse = minimumCodeRequiringNurse;
    }

    public TriageCode MinimumCodeRequiringNurse { get; }

    public bool RequiresNurseAssistance(TriageCode effectiveCode) =>
        effectiveCode >= MinimumCodeRequiringNurse;
}

