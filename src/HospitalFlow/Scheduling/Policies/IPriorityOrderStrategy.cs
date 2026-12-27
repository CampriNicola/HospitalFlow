using System;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Scheduling.Policies;

/// <summary>
/// Strategia pura (OCP) per determinare da quale coda di priorità estrarre il prossimo paziente.
/// </summary>
public interface IPriorityOrderStrategy
{
    /// <summary>
    /// Dato il numero di pazienti presenti per ogni <see cref="TriageCode"/> (indicizzato per valore enum),
    /// seleziona il codice della prossima coda da servire.
    /// </summary>
    bool TrySelectNextCode(ReadOnlySpan<int> countsByCode, out TriageCode selectedCode);
}

