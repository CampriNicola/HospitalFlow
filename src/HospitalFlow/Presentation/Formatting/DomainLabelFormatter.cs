using System;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Formatting;

/// <summary>
/// Converte gli enum di dominio e telemetria in etichette italiane chiare e colori coerenti,
/// mantenendo il linguaggio ubiquo documentato in <c>REQUIREMENTS.md</c> e <c>ARCHITECTURE.md</c>.
/// </summary>
internal static class DomainLabelFormatter
{
    public static string ToDisplayName(TriageCode code) => code switch
    {
        TriageCode.White => "Bianco",
        TriageCode.Green => "Verde",
        TriageCode.LightBlue => "Azzurro",
        TriageCode.Orange => "Arancione",
        TriageCode.Red => "Rosso",
        _ => code.ToString()
    };

    public static ConsoleColor ToColor(TriageCode code) => code switch
    {
        TriageCode.White => ConsoleColor.White,
        TriageCode.Green => ConsoleColor.Green,
        TriageCode.LightBlue => ConsoleColor.Cyan,
        TriageCode.Orange => ConsoleColor.DarkYellow,
        TriageCode.Red => ConsoleColor.Red,
        _ => ConsoleColor.Gray
    };

    public static string ToDisplayName(StaffRole role) => role switch
    {
        StaffRole.Nurse => "Infermiere",
        StaffRole.Doctor => "Medico",
        _ => role.ToString()
    };

    public static string ToDisplayName(BottleneckSeverity severity) => severity switch
    {
        BottleneckSeverity.Info => "INFO",
        BottleneckSeverity.Warning => "ATTENZIONE",
        BottleneckSeverity.Critical => "CRITICO",
        _ => severity.ToString().ToUpperInvariant()
    };

    public static ConsoleColor ToColor(BottleneckSeverity severity) => severity switch
    {
        BottleneckSeverity.Info => ConsoleColor.Cyan,
        BottleneckSeverity.Warning => ConsoleColor.Yellow,
        BottleneckSeverity.Critical => ConsoleColor.Red,
        _ => ConsoleColor.Gray
    };

    public static string ToDisplayName(BottleneckType type) => type switch
    {
        BottleneckType.WaitingRoomSaturation => "Saturazione sala d'attesa",
        BottleneckType.HighDiversionRate => "Tasso elevato di dirottamenti",
        BottleneckType.NurseTriageSaturation => "Saturazione infermieri (triage)",
        BottleneckType.DoctorTreatmentSaturation => "Saturazione medici (trattamento)",
        BottleneckType.StarvationRisk => "Rischio starvation / attese critiche",
        BottleneckType.ConservationInvariantViolation => "Violazione invariante conservazione",
        _ => type.ToString()
    };

    public static string ToDiagnosticDescription(BottleneckFinding finding) => finding.Type switch
    {
        BottleneckType.WaitingRoomSaturation =>
            $"Occupazione picco {FormattingHelpers.FormatPercent(finding.ObservedValue)} (soglia {FormattingHelpers.FormatPercent(finding.ThresholdValue)}): la sala d'attesa si è riempita completamente.",
        BottleneckType.HighDiversionRate =>
            $"Dirottato il {FormattingHelpers.FormatPercent(finding.ObservedValue)} dei pazienti (soglia {FormattingHelpers.FormatPercent(finding.ThresholdValue)}): capacità di ingresso insufficiente.",
        BottleneckType.NurseTriageSaturation =>
            $"Utilizzo medio infermieri {FormattingHelpers.FormatPercent(finding.ObservedValue)} (soglia {FormattingHelpers.FormatPercent(finding.ThresholdValue)}): il triage rappresenta un collo di bottiglia.",
        BottleneckType.DoctorTreatmentSaturation =>
            $"Utilizzo medio medici {FormattingHelpers.FormatPercent(finding.ObservedValue)} (soglia {FormattingHelpers.FormatPercent(finding.ThresholdValue)}): il pool medici è sotto pressione.",
        BottleneckType.StarvationRisk =>
            $"Rilevati {finding.ObservedValue:0} casi di superamento soglia critica o pazienti non serviti (soglia {finding.ThresholdValue:0}): valutare soglie di aging o risorse.",
        BottleneckType.ConservationInvariantViolation =>
            "Attenzione: Generati != Dimessi + Dirottati + Rimasti. Verificare il drenaggio degli eventi o la pipeline.",
        _ =>
            $"Valore osservato: {finding.ObservedValue:0.##} (soglia: {finding.ThresholdValue:0.##})."
    };
}

