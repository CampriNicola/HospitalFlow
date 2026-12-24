namespace HospitalFlow.Configuration;

/// <summary>
/// Politica operativa di gestione dell'overflow quando la sala d'attesa raggiunge la capienza massima.
/// </summary>
public enum WaitingRoomOverflowMode
{
    /// <summary>
    /// Dirottamento immediato dei nuovi arrivi verso un altro ospedale quando la sala è piena.
    /// </summary>
    ImmediateDiversion = 0,

    /// <summary>
    /// Attesa controllata (backpressure): i produttori attendono che si liberi un posto in sala.
    /// </summary>
    Backpressure = 1
}

