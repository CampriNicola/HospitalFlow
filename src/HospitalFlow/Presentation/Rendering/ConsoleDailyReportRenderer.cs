using System;
using System.Collections.Generic;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Presentation.Console;
using HospitalFlow.Presentation.Contracts;
using HospitalFlow.Presentation.Formatting;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Rendering;

/// <summary>
/// Renderizza il report finale strutturato di fine giornata a partire dal <see cref="DailyReport"/>
/// prodotto dalla telemetria, organizzando le sezioni esattamente in base ai gruppi di metriche
/// (Finestra osservata, Volumi e invariante, Metriche per codice, Equità/Starvation,
/// Efficienza risorse e sala d'attesa, Analisi diagnostica).
/// </summary>
public sealed class ConsoleDailyReportRenderer : IReportPresenter
{
    private static readonly TriageCode[] DisplayOrder =
    [
        TriageCode.Red,
        TriageCode.Orange,
        TriageCode.LightBlue,
        TriageCode.Green,
        TriageCode.White
    ];

    private readonly IConsoleWriter _console;
    private readonly int _frameWidth;
    private readonly bool _includeResourceDetails;

    public ConsoleDailyReportRenderer(
        IConsoleWriter console,
        int frameWidth = 78,
        bool includeResourceDetails = true)
    {
        ArgumentNullException.ThrowIfNull(console);

        if (frameWidth < 60)
        {
            throw new ArgumentOutOfRangeException(nameof(frameWidth), frameWidth, "La larghezza minima è 60 caratteri.");
        }

        _console = console;
        _frameWidth = frameWidth;
        _includeResourceDetails = includeResourceDetails;
    }

    /// <inheritdoc />
    public void RenderFinalReport(DailyReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var doubleRule = FormattingHelpers.HorizontalRule(_frameWidth, '═');

        _console.WriteBlankLine();
        _console.WriteLine(doubleRule, ConsoleColor.Cyan);
        _console.WriteLine(FormattingHelpers.CenteredBanner("HOSPITALFLOW — REPORT FINALE DI FINE GIORNATA", _frameWidth), ConsoleColor.Cyan);
        _console.WriteLine(doubleRule, ConsoleColor.Cyan);

        RenderOverviewSection(report);
        RenderVolumesSection(report.Volumes);
        RenderTriageCodeSection(report.MetricsByCode);
        RenderStarvationSection(report.Starvation);
        RenderResourceEfficiencySection(report.ResourceEfficiency);
        RenderDiagnosticsSection(report.Diagnostics);

        _console.WriteBlankLine();
        _console.WriteLine(doubleRule, ConsoleColor.Cyan);
        _console.WriteBlankLine();
    }

    private void RenderOverviewSection(DailyReport report)
    {
        RenderSectionHeader("1. FINESTRA OSSERVATA");
        _console.WriteLine($"  Primo evento registrato : {FormattingHelpers.FormatDateTime(report.FirstEventAt)}");
        _console.WriteLine($"  Ultimo evento registrato: {FormattingHelpers.FormatDateTime(report.LastEventAt)}");
        _console.WriteLine($"  Durata simulata osserv. : {FormattingHelpers.FormatDuration(report.ObservedDuration)}");
        _console.WriteLine($"  Eventi elaborati totali : {report.ProcessedEventCount}");
    }

    private void RenderVolumesSection(VolumeMetrics v)
    {
        RenderSectionHeader("2. VOLUMI PAZIENTI E INVARIANTE DI CONSERVAZIONE");
        _console.WriteLine($"  Generati totali         : {v.GeneratedCount}");
        _console.WriteLine($"  Ammessi in sala attesa  : {v.AdmittedCount}");
        _console.WriteLine(
            [
                new("  Dimessi / Trattati      : "),
                new(v.DischargedCount.ToString(), ConsoleColor.Green)
            ]);
        _console.WriteLine(
            [
                new("  Dirottati (sala piena)  : "),
                new(v.DivertedCount.ToString(), v.DivertedCount > 0 ? ConsoleColor.Red : ConsoleColor.Gray)
            ]);
        _console.WriteLine($"  Rimasti a fine giornata : {v.RemainingCount}");

        if (v.RemainingCount > 0)
        {
            _console.WriteLine(
                $"    - Non ancora ammessi  : {v.ArrivedUnprocessedRemaining}", ConsoleColor.DarkGray);
            _console.WriteLine(
                $"    - In sala d'attesa    : {v.InWaitingRoomRemaining}", ConsoleColor.DarkGray);
            _console.WriteLine(
                $"    - In coda medica      : {v.InMedicalQueueRemaining}", ConsoleColor.DarkGray);
            _console.WriteLine(
                $"    - In trattamento      : {v.InTreatmentRemaining}", ConsoleColor.DarkGray);
        }

        var rhs = v.DischargedCount + v.DivertedCount + v.RemainingCount;
        var ok = v.IsConservationInvariantSatisfied;
        _console.WriteLine(
            [
                new("  Invariante (G = D+R+M)  : "),
                new($"{v.GeneratedCount} == {v.DischargedCount} + {v.DivertedCount} + {v.RemainingCount} ({rhs}) -> "),
                new(ok ? "VERIFICATA" : "VIOLATA", ok ? ConsoleColor.Green : ConsoleColor.Red)
            ]);
    }

    private void RenderTriageCodeSection(IReadOnlyDictionary<TriageCode, TriageCodeMetrics> metricsByCode)
    {
        RenderSectionHeader("3. STATISTICHE PER CODICE DI PRIORITÀ");

        _console.WriteLine(
            "  Codice      Arr  Dir  Dim(I/F)  Prom(Out/In)  Attesa Min/Med/P95/Max        Perm. Med/Max",
            ConsoleColor.DarkGray);
        _console.WriteLine("  " + FormattingHelpers.HorizontalRule(_frameWidth - 4, '─'), ConsoleColor.DarkGray);

        foreach (var code in DisplayOrder)
        {
            if (!metricsByCode.TryGetValue(code, out var m))
            {
                continue;
            }

            var waitSummary = m.QueueWaitTime.SampleCount > 0
                ? $"{FormattingHelpers.FormatDuration(m.QueueWaitTime.Min)}/{FormattingHelpers.FormatDuration(m.QueueWaitTime.Mean)}/{FormattingHelpers.FormatDuration(m.QueueWaitTime.P95)}/{FormattingHelpers.FormatDuration(m.QueueWaitTime.Max)}"
                : "-";

            var staySummary = m.TotalStayTime.SampleCount > 0
                ? $"{FormattingHelpers.FormatDuration(m.TotalStayTime.Mean)}/{FormattingHelpers.FormatDuration(m.TotalStayTime.Max)}"
                : "-";

            _console.WriteLine(
                [
                    new("  "),
                    new($"{DomainLabelFormatter.ToDisplayName(code),-10}", DomainLabelFormatter.ToColor(code)),
                    new($"  {m.ArrivedCount,3}  {m.DivertedCount,3}  {m.DischargedByInitialCodeCount,3}/{m.DischargedByFinalCodeCount,-3}   "),
                    new($"{m.PromotionsOutCount,4}/{m.PromotionsInCount,-4}     "),
                    new($"{waitSummary,-26}  {staySummary}")
                ]);
        }
    }

    private void RenderStarvationSection(StarvationMetrics s)
    {
        RenderSectionHeader("4. EQUITÀ E INDICATORI DI STARVATION");
        _console.WriteLine($"  Promozioni totali aging : {s.TotalAgingPromotions}");
        _console.WriteLine($"  Pazienti distinti prom. : {s.DistinctPromotedPatients}");
        _console.WriteLine(
            [
                new("  Superamenti soglia crit.: "),
                new(
                    s.CriticalWaitThresholdExceedances.ToString(),
                    s.CriticalWaitThresholdExceedances > 0 ? ConsoleColor.Yellow : ConsoleColor.Green)
            ]);
        _console.WriteLine(
            [
                new("  Pazienti non serviti    : "),
                new(
                    s.UnservedPatientsAtEnd.ToString(),
                    s.UnservedPatientsAtEnd > 0 ? ConsoleColor.Yellow : ConsoleColor.Green)
            ]);
    }

    private void RenderResourceEfficiencySection(ResourceEfficiencyMetrics r)
    {
        RenderSectionHeader("5. EFFICIENZA RISORSE, SALA D'ATTESA E CODE");
        _console.WriteLine(
            [
                new("  Utilizzo medio inferm.  : "),
                new($"{FormattingHelpers.BuildBar(r.AverageNurseUtilizationRatio)} "),
                new($"{FormattingHelpers.FormatPercent(r.AverageNurseUtilizationRatio)}  (inattivi medi: {FormattingHelpers.FormatDuration(r.AverageNurseIdleDuration)})")
            ]);
        _console.WriteLine(
            [
                new("  Utilizzo medio medici   : "),
                new($"{FormattingHelpers.BuildBar(r.AverageDoctorUtilizationRatio)} "),
                new($"{FormattingHelpers.FormatPercent(r.AverageDoctorUtilizationRatio)}  (inattivi medi: {FormattingHelpers.FormatDuration(r.AverageDoctorIdleDuration)})")
            ]);
        _console.WriteLine(
            [
                new("  Sala d'attesa (picco)   : "),
                new($"{FormattingHelpers.BuildBar(r.WaitingRoomSaturationRatio)} "),
                new($"{r.PeakWaitingRoomOccupancy}/{r.WaitingRoomCapacity} ({FormattingHelpers.FormatPercent(r.WaitingRoomSaturationRatio)})")
            ]);
        _console.WriteLine($"  Lunghezza max coda med. : {r.MaxMedicalQueueLength}");
        _console.WriteLine($"  Trattamenti collaborat. : {r.CollaborativeTreatmentsCount}");

        if (_includeResourceDetails && r.ResourceDetails.Count > 0)
        {
            _console.WriteBlankLine();
            _console.WriteLine("  Risorsa          Ruolo        Casi   Lavoro      Inattività  Utilizzo", ConsoleColor.DarkGray);
            _console.WriteLine("  " + FormattingHelpers.HorizontalRule(_frameWidth - 4, '─'), ConsoleColor.DarkGray);

            foreach (var detail in r.ResourceDetails)
            {
                var roleLabel = DomainLabelFormatter.ToDisplayName(detail.Role);
                _console.WriteLine(
                    $"  #{detail.ResourceId.Value,-14} {roleLabel,-11} {detail.HandledCases,4}   {FormattingHelpers.FormatDuration(detail.BusyDuration),-10}  {FormattingHelpers.FormatDuration(detail.IdleDuration),-10}  {FormattingHelpers.FormatPercent(detail.UtilizationRatio)}");
            }
        }
    }

    private void RenderDiagnosticsSection(IReadOnlyList<BottleneckFinding> diagnostics)
    {
        RenderSectionHeader("6. ANALISI DIAGNOSTICA E COLLI DI BOTTIGLIA");

        if (diagnostics.Count == 0)
        {
            _console.WriteLine("  Nessuna anomalia o collo di bottiglia rilevato. Sistema in equilibrio.", ConsoleColor.Green);
            return;
        }

        foreach (var finding in diagnostics)
        {
            _console.WriteLine(
                [
                    new($"  [{DomainLabelFormatter.ToDisplayName(finding.Severity)}] ", DomainLabelFormatter.ToColor(finding.Severity)),
                    new($"{DomainLabelFormatter.ToDisplayName(finding.Type)}: ", ConsoleColor.White),
                    new(DomainLabelFormatter.ToDiagnosticDescription(finding), ConsoleColor.Gray)
                ]);
        }
    }

    private void RenderSectionHeader(string title)
    {
        _console.WriteBlankLine();
        _console.WriteLine(title, ConsoleColor.Cyan);
        _console.WriteLine(FormattingHelpers.HorizontalRule(_frameWidth, '─'), ConsoleColor.DarkGray);
    }
}

