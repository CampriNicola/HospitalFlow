using HospitalFlow.Domain.Admissions.ValueObjects;

namespace HospitalFlow.Domain.Admissions.Policies;

/// <summary>
/// Contratto puro per la decisione di ammissione o gestione overflow della sala d'attesa.
/// </summary>
public interface IAdmissionPolicy
{
    AdmissionOutcome Evaluate(int currentOccupancy, int capacity);
}

