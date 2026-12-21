using System;
using HospitalFlow.Domain.Admissions.ValueObjects;

namespace HospitalFlow.Domain.Admissions.Policies;

/// <summary>
/// Politica alternativa di overflow (backpressure): se la sala d'attesa è piena,
/// richiede l'attesa del produttore finché non si libera un posto.
/// </summary>
public sealed class BackpressureAdmissionPolicy : IAdmissionPolicy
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
            : AdmissionOutcome.Wait;
    }
}

