using System.Collections.Generic;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Aggregation;

/// <summary>
/// Analizzatore puro che rileva colli di bottiglia e anomalie strutturate a partire dalle metriche aggregate,
/// senza produrre testo formattato per la console.
/// </summary>
internal static class DiagnosticAnalyzer
{
    private const double HighUtilizationThreshold = 0.85;
    private const double CriticalUtilizationThreshold = 0.95;
    private const double WaitingRoomSaturationThreshold = 1.0;
    private const double HighDiversionRateThreshold = 0.10;
    private const double CriticalDiversionRateThreshold = 0.25;

    public static IReadOnlyList<BottleneckFinding> Analyze(
        VolumeMetrics volumes,
        StarvationMetrics starvation,
        ResourceEfficiencyMetrics resources)
    {
        var findings = new List<BottleneckFinding>();

        if (!volumes.IsConservationInvariantSatisfied)
        {
            var delta = volumes.GeneratedCount - (volumes.DischargedCount + volumes.DivertedCount + volumes.RemainingCount);
            findings.Add(new BottleneckFinding(
                BottleneckType.ConservationInvariantViolation,
                BottleneckSeverity.Critical,
                ObservedValue: delta,
                ThresholdValue: 0.0));
        }

        if (resources.WaitingRoomCapacity > 0 &&
            resources.WaitingRoomSaturationRatio >= WaitingRoomSaturationThreshold)
        {
            findings.Add(new BottleneckFinding(
                BottleneckType.WaitingRoomSaturation,
                volumes.DivertedCount > 0 ? BottleneckSeverity.Warning : BottleneckSeverity.Info,
                ObservedValue: resources.WaitingRoomSaturationRatio,
                ThresholdValue: WaitingRoomSaturationThreshold));
        }

        if (volumes.GeneratedCount > 0)
        {
            var diversionRate = volumes.DivertedCount / (double)volumes.GeneratedCount;
            if (diversionRate >= HighDiversionRateThreshold)
            {
                findings.Add(new BottleneckFinding(
                    BottleneckType.HighDiversionRate,
                    diversionRate >= CriticalDiversionRateThreshold ? BottleneckSeverity.Critical : BottleneckSeverity.Warning,
                    ObservedValue: diversionRate,
                    ThresholdValue: HighDiversionRateThreshold));
            }
        }

        if (resources.AverageNurseUtilizationRatio >= HighUtilizationThreshold)
        {
            findings.Add(new BottleneckFinding(
                BottleneckType.NurseTriageSaturation,
                resources.AverageNurseUtilizationRatio >= CriticalUtilizationThreshold ? BottleneckSeverity.Critical : BottleneckSeverity.Warning,
                ObservedValue: resources.AverageNurseUtilizationRatio,
                ThresholdValue: HighUtilizationThreshold));
        }

        if (resources.AverageDoctorUtilizationRatio >= HighUtilizationThreshold)
        {
            findings.Add(new BottleneckFinding(
                BottleneckType.DoctorTreatmentSaturation,
                resources.AverageDoctorUtilizationRatio >= CriticalUtilizationThreshold ? BottleneckSeverity.Critical : BottleneckSeverity.Warning,
                ObservedValue: resources.AverageDoctorUtilizationRatio,
                ThresholdValue: HighUtilizationThreshold));
        }

        if (starvation.TotalAgingPromotions > 0 ||
            starvation.CriticalWaitThresholdExceedances > 0 ||
            starvation.UnservedPatientsAtEnd > 0)
        {
            var severity = starvation.CriticalWaitThresholdExceedances > 0 || starvation.UnservedPatientsAtEnd > 0
                ? BottleneckSeverity.Warning
                : BottleneckSeverity.Info;

            var observed = starvation.CriticalWaitThresholdExceedances > 0
                ? starvation.CriticalWaitThresholdExceedances
                : starvation.TotalAgingPromotions + starvation.UnservedPatientsAtEnd;

            findings.Add(new BottleneckFinding(
                BottleneckType.StarvationRisk,
                severity,
                ObservedValue: observed,
                ThresholdValue: 0.0));
        }

        return findings;
    }
}

