using System;
using HospitalFlow.Presentation.Console;
using HospitalFlow.Presentation.Contracts;
using HospitalFlow.Presentation.Formatting;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Rendering;

/// <summary>
/// Renderizza una dashboard compatta e leggibile a partire dallo snapshot <see cref="DailyReport"/>
/// prodotto dalla telemetria, suddivisa per area tematica (Volumi, Risorse &amp; Sala d'attesa,
/// Starvation/Aging, Segnalazioni diagnostiche).
/// </summary>
public sealed class ConsoleDashboardRenderer : IDashboardPresenter
{
    private readonly IConsoleWriter _console;
    private readonly int _frameWidth;

    public ConsoleDashboardRenderer(IConsoleWriter console, int frameWidth = 78)
    {
        ArgumentNullException.ThrowIfNull(console);

        if (frameWidth < 60)
        {
            throw new ArgumentOutOfRangeException(nameof(frameWidth), frameWidth, "La larghezza minima è 60 caratteri.");
        }

        _console = console;
        _frameWidth = frameWidth;
    }

    /// <inheritdoc />
    public void RenderDashboard(DailyReport snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var rule = FormattingHelpers.HorizontalRule(_frameWidth, '─');
        var v = snapshot.Volumes;
        var r = snapshot.ResourceEfficiency;
        var s = snapshot.Starvation;

        _console.WriteBlankLine();
        _console.WriteLine(rule, ConsoleColor.DarkCyan);
        _console.WriteLine(
            [
                new("  DASHBOARD LIVE  ", ConsoleColor.Cyan),
                new($"| Durata: {FormattingHelpers.FormatDuration(snapshot.ObservedDuration)} ", ConsoleColor.Gray),
                new($"| Eventi: {snapshot.ProcessedEventCount} ", ConsoleColor.Gray),
                new(
                    v.IsConservationInvariantSatisfied ? "| Invariante: OK" : "| Invariante: VIOLATA",
                    v.IsConservationInvariantSatisfied ? ConsoleColor.Green : ConsoleColor.Red)
            ]);
        _console.WriteLine(rule, ConsoleColor.DarkCyan);

        _console.WriteLine(
            [
                new("  Volumi      : ", ConsoleColor.Gray),
                new($"Generati {v.GeneratedCount}  |  Ammessi {v.AdmittedCount}  |  "),
                new($"Dimessi {v.DischargedCount}", ConsoleColor.Green),
                new("  |  "),
                new($"Dirottati {v.DivertedCount}", v.DivertedCount > 0 ? ConsoleColor.Red : ConsoleColor.Gray),
                new("  |  "),
                new($"Attivi {v.RemainingCount}", ConsoleColor.Yellow)
            ]);

        _console.WriteLine(
            [
                new("  Flusso      : ", ConsoleColor.Gray),
                new($"In sala {v.InWaitingRoomRemaining}  |  Coda medica {v.InMedicalQueueRemaining} (picco {r.MaxMedicalQueueLength})  |  In visita {v.InTreatmentRemaining}")
            ]);

        _console.WriteLine(
            [
                new("  Sala attesa : ", ConsoleColor.Gray),
                new($"{FormattingHelpers.BuildBar(r.WaitingRoomSaturationRatio)} "),
                new($"{r.PeakWaitingRoomOccupancy}/{r.WaitingRoomCapacity} ({FormattingHelpers.FormatPercent(r.WaitingRoomSaturationRatio)})", r.WaitingRoomSaturationRatio >= 1.0 ? ConsoleColor.Red : ConsoleColor.Gray)
            ]);

        _console.WriteLine(
            [
                new("  Infermieri  : ", ConsoleColor.Gray),
                new($"{FormattingHelpers.BuildBar(r.AverageNurseUtilizationRatio)} "),
                new($"{FormattingHelpers.FormatPercent(r.AverageNurseUtilizationRatio)} utilizzo medio", r.AverageNurseUtilizationRatio >= 0.90 ? ConsoleColor.Yellow : ConsoleColor.Gray)
            ]);

        _console.WriteLine(
            [
                new("  Medici      : ", ConsoleColor.Gray),
                new($"{FormattingHelpers.BuildBar(r.AverageDoctorUtilizationRatio)} "),
                new($"{FormattingHelpers.FormatPercent(r.AverageDoctorUtilizationRatio)} utilizzo medio", r.AverageDoctorUtilizationRatio >= 0.90 ? ConsoleColor.Yellow : ConsoleColor.Gray)
            ]);

        _console.WriteLine(
            [
                new("  Equità      : ", ConsoleColor.Gray),
                new($"Promozioni aging {s.TotalAgingPromotions} ({s.DistinctPromotedPatients} pazienti)  |  "),
                new(
                    $"Soglie critiche superate {s.CriticalWaitThresholdExceedances}",
                    s.CriticalWaitThresholdExceedances > 0 ? ConsoleColor.Yellow : ConsoleColor.Gray)
            ]);

        if (snapshot.Diagnostics.Count > 0)
        {
            _console.WriteLine("  Diagnostica :", ConsoleColor.Yellow);
            foreach (var finding in snapshot.Diagnostics)
            {
                _console.WriteLine(
                    [
                        new($"    [{DomainLabelFormatter.ToDisplayName(finding.Severity)}] ", DomainLabelFormatter.ToColor(finding.Severity)),
                        new(DomainLabelFormatter.ToDisplayName(finding.Type))
                    ]);
            }
        }

        _console.WriteLine(rule, ConsoleColor.DarkCyan);
        _console.WriteBlankLine();
    }
}

