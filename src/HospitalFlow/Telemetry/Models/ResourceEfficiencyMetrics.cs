using System;
using System.Collections.Generic;

namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Metriche aggregate di efficienza del personale sanitario, delle code e della sala d'attesa.
/// </summary>
public sealed record ResourceEfficiencyMetrics(
    double AverageNurseUtilizationRatio,
    double AverageDoctorUtilizationRatio,
    TimeSpan AverageNurseIdleDuration,
    TimeSpan AverageDoctorIdleDuration,
    int WaitingRoomCapacity,
    int PeakWaitingRoomOccupancy,
    double WaitingRoomSaturationRatio,
    int MaxMedicalQueueLength,
    int CollaborativeTreatmentsCount,
    IReadOnlyList<ResourceUsageMetrics> ResourceDetails);

