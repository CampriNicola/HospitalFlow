namespace HospitalFlow.Scheduling.Diagnostics;

/// <summary>
/// Categorie esplicite degli errori che possono verificarsi nella pipeline di scheduling.
/// </summary>
public enum SchedulingErrorReason
{
    /// <summary>
    /// Il paziente non si trova nello stato di dominio atteso (<c>InMedicalQueue</c>).
    /// </summary>
    InvalidPatientState = 0,

    /// <summary>
    /// Il paziente è già presente in coda (tentativo di doppio accodamento).
    /// </summary>
    DuplicatePatient = 1,

    /// <summary>
    /// Lo scheduler è stato chiuso (graceful shutdown) e non accetta nuovi pazienti.
    /// </summary>
    SchedulerCompleted = 2,

    /// <summary>
    /// L'istante temporale fornito non è coerente con lo stato del paziente.
    /// </summary>
    InvalidTimestamp = 3,

    /// <summary>
    /// Violazione di una regola o invariante durante la promozione di priorità per aging.
    /// </summary>
    AgingInvariantViolation = 4
}

