namespace HospitalFlow.Scheduling.Contracts;

/// <summary>
/// Contratto dedicato (ISP) al controllo del ciclo di vita e alla chiusura ordinata (drain)
/// dello scheduler.
/// </summary>
public interface ISchedulingLifecycle
{
    /// <summary>
    /// Indica se lo scheduler è stato chiuso ai nuovi ingressi.
    /// </summary>
    bool IsCompleted { get; }

    /// <summary>
    /// Segnala che non verranno più accodati nuovi pazienti e sblocca eventuali consumatori
    /// in attesa dopo lo smaltimento dei pazienti già presenti.
    /// Operazione idempotente.
    /// </summary>
    void Complete();
}

