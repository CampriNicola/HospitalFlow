using System;
using HospitalFlow.Domain.Admissions.ValueObjects;

namespace HospitalFlow.Domain.Admissions.Policies;

/// <summary>
/// Politica predefinita di overflow: ammette il paziente se c'è posto,
/// altrimenti dispone il dirottamento immediato.
/// </summary>
public sealed class ImmediateDiversionPolicy : IAdmissionPolicy
{
    public AdmissionOutcome Evaluate(int currentOccupancy, int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                "La capienza della sala d'attesa deve essere strettamente positiva.");
        }

        if (currentOccupancy < 0 || currentOccupancy > capacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(currentOccupancy),
                currentOccupancy,
                $"L'occupazione corrente deve essere compresa tra 0 e {capacity}.");
        }

        return currentOccupancy < capacity
            ? AdmissionOutcome.Admitted
            : AdmissionOutcome.Diverted;
    }
}

