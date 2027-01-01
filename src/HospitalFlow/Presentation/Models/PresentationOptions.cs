using System;

namespace HospitalFlow.Presentation.Models;

/// <summary>
/// Opzioni immutabili di configurazione del layer <c>Presentation</c>.
/// </summary>
public sealed record PresentationOptions
{
    /// <summary>
    /// Abilita la colorazione ANSI/console quando l'output non è rediretto.
    /// </summary>
    public bool UseColors { get; init; } = true;

    /// <summary>
    /// Abilita lo streaming in tempo reale dei log relativi ai Domain Event.
    /// </summary>
    public bool EnableEventLog { get; init; } = true;

    /// <summary>
    /// Abilita la stampa periodica della dashboard riepilogativa durante la simulazione.
    /// </summary>
    public bool EnableLiveDashboard { get; init; } = true;

    /// <summary>
    /// Intervallo di aggiornamento della dashboard riepilogativa.
    /// </summary>
    public TimeSpan DashboardInterval { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Mostra nel report finale il dettaglio per singolo infermiere e singolo medico.
    /// </summary>
    public bool IncludeResourceDetailsInReport { get; init; } = true;

    /// <summary>
    /// Larghezza in caratteri della cornice testuale per dashboard e report.
    /// </summary>
    public int FrameWidth { get; init; } = 78;

    public static PresentationOptions Default { get; } = new();

    public void Validate()
    {
        if (DashboardInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DashboardInterval),
                DashboardInterval,
                "L'intervallo di aggiornamento della dashboard deve essere strettamente positivo.");
        }

        if (FrameWidth < 60)
        {
            throw new ArgumentOutOfRangeException(
                nameof(FrameWidth),
                FrameWidth,
                "La larghezza del layout deve essere almeno di 60 caratteri.");
        }
    }
}

