using System;
using HospitalFlow.Domain.Staffing.ValueObjects;

namespace HospitalFlow.Telemetry.Models;

/// <summary>
/// Ruolo sanitario della risorsa monitorata nelle statistiche di utilizzo.
/// </summary>
public enum StaffRole
{
    Nurse = 0,
    Doctor = 1
}

/// <summary>
/// Metriche di efficienza e carico per una singola risorsa sanitaria (infermiere o medico).
/// </summary>
public sealed record ResourceUsageMetrics(
    ResourceId ResourceId,
    StaffRole Role,
    int HandledCases,
    TimeSpan BusyDuration,
    TimeSpan IdleDuration,
    double UtilizationRatio);

