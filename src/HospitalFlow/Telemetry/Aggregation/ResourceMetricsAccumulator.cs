using System;
using System.Collections.Generic;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Aggregation;

/// <summary>
/// Accumula l'utilizzo di infermieri e medici, la saturazione della sala d'attesa
/// e la lunghezza massima della coda medica.
/// </summary>
internal sealed class ResourceMetricsAccumulator
{
    private readonly Dictionary<ResourceId, ResourceBucket> _resources = [];
    private readonly Dictionary<PatientId, ActiveTreatment> _activeTreatments = [];

    private int _waitingRoomCapacity;
    private int _peakWaitingRoomOccupancy;
    private int _currentMedicalQueueLength;
    private int _maxMedicalQueueLength;
    private int _collaborativeTreatmentsCount;

    public void RecordAdmitted(int currentOccupancy, int capacity)
    {
        if (capacity > _waitingRoomCapacity)
        {
            _waitingRoomCapacity = capacity;
        }

        if (currentOccupancy > _peakWaitingRoomOccupancy)
        {
            _peakWaitingRoomOccupancy = currentOccupancy;
        }
    }

    public void RecordTriageCompleted(ResourceId nurseId, TimeSpan duration)
    {
        var nurse = GetOrCreate(nurseId, StaffRole.Nurse);
        nurse.HandledCases++;
        nurse.AccumulatedBusyDuration += SanitizeDuration(duration);

        _currentMedicalQueueLength++;
        if (_currentMedicalQueueLength > _maxMedicalQueueLength)
        {
            _maxMedicalQueueLength = _currentMedicalQueueLength;
        }
    }

    public void RecordTreatmentStarted(
        PatientId patientId,
        ResourceId doctorId,
        ResourceId? assistingNurseId,
        DateTimeOffset startedAt)
    {
        if (_currentMedicalQueueLength > 0)
        {
            _currentMedicalQueueLength--;
        }

        GetOrCreate(doctorId, StaffRole.Doctor);
        if (assistingNurseId.HasValue)
        {
            GetOrCreate(assistingNurseId.Value, StaffRole.Nurse);
            _collaborativeTreatmentsCount++;
        }

        _activeTreatments[patientId] = new ActiveTreatment(doctorId, assistingNurseId, startedAt);
    }

    public void RecordDischarged(PatientId patientId, ResourceId doctorId, DateTimeOffset dischargedAt)
    {
        var doctor = GetOrCreate(doctorId, StaffRole.Doctor);
        doctor.HandledCases++;

        if (_activeTreatments.Remove(patientId, out var active))
        {
            var elapsed = SanitizeDuration(dischargedAt - active.StartedAt);
            doctor.AccumulatedBusyDuration += elapsed;

            if (active.AssistingNurseId.HasValue)
            {
                var nurse = GetOrCreate(active.AssistingNurseId.Value, StaffRole.Nurse);
                nurse.AccumulatedBusyDuration += elapsed;
            }
        }
    }

    public ResourceEfficiencyMetrics BuildSnapshot(TimeSpan observedDuration, DateTimeOffset? observationEnd)
    {
        var details = new List<ResourceUsageMetrics>(_resources.Count);
        double nurseUtilSum = 0;
        long nurseIdleTicksSum = 0;
        var nurseCount = 0;

        double doctorUtilSum = 0;
        long doctorIdleTicksSum = 0;
        var doctorCount = 0;

        foreach (var (resourceId, bucket) in _resources)
        {
            var busy = bucket.AccumulatedBusyDuration;
            if (observationEnd.HasValue)
            {
                foreach (var active in _activeTreatments.Values)
                {
                    if (active.DoctorId == resourceId || active.AssistingNurseId == resourceId)
                    {
                        busy += SanitizeDuration(observationEnd.Value - active.StartedAt);
                    }
                }
            }

            if (observedDuration > TimeSpan.Zero && busy > observedDuration)
            {
                busy = observedDuration;
            }

            var idle = observedDuration > busy ? observedDuration - busy : TimeSpan.Zero;
            var utilization = observedDuration > TimeSpan.Zero
                ? Math.Clamp(busy.TotalSeconds / observedDuration.TotalSeconds, 0.0, 1.0)
                : 0.0;

            details.Add(new ResourceUsageMetrics(
                ResourceId: resourceId,
                Role: bucket.Role,
                HandledCases: bucket.HandledCases,
                BusyDuration: busy,
                IdleDuration: idle,
                UtilizationRatio: utilization));

            if (bucket.Role == StaffRole.Nurse)
            {
                nurseCount++;
                nurseUtilSum += utilization;
                nurseIdleTicksSum += idle.Ticks;
            }
            else
            {
                doctorCount++;
                doctorUtilSum += utilization;
                doctorIdleTicksSum += idle.Ticks;
            }
        }

        details.Sort(static (a, b) => a.ResourceId.Value.CompareTo(b.ResourceId.Value));

        var waitingRoomSaturation = _waitingRoomCapacity > 0
            ? Math.Clamp(_peakWaitingRoomOccupancy / (double)_waitingRoomCapacity, 0.0, 1.0)
            : 0.0;

        return new ResourceEfficiencyMetrics(
            AverageNurseUtilizationRatio: nurseCount > 0 ? nurseUtilSum / nurseCount : 0.0,
            AverageDoctorUtilizationRatio: doctorCount > 0 ? doctorUtilSum / doctorCount : 0.0,
            AverageNurseIdleDuration: nurseCount > 0 ? TimeSpan.FromTicks(nurseIdleTicksSum / nurseCount) : TimeSpan.Zero,
            AverageDoctorIdleDuration: doctorCount > 0 ? TimeSpan.FromTicks(doctorIdleTicksSum / doctorCount) : TimeSpan.Zero,
            WaitingRoomCapacity: _waitingRoomCapacity,
            PeakWaitingRoomOccupancy: _peakWaitingRoomOccupancy,
            WaitingRoomSaturationRatio: waitingRoomSaturation,
            MaxMedicalQueueLength: _maxMedicalQueueLength,
            CollaborativeTreatmentsCount: _collaborativeTreatmentsCount,
            ResourceDetails: details);
    }

    private ResourceBucket GetOrCreate(ResourceId resourceId, StaffRole role)
    {
        if (!_resources.TryGetValue(resourceId, out var bucket))
        {
            bucket = new ResourceBucket(role);
            _resources[resourceId] = bucket;
        }

        return bucket;
    }

    private static TimeSpan SanitizeDuration(TimeSpan duration) =>
        duration < TimeSpan.Zero ? TimeSpan.Zero : duration;

    private sealed class ResourceBucket(StaffRole role)
    {
        public StaffRole Role { get; } = role;
        public int HandledCases { get; set; }
        public TimeSpan AccumulatedBusyDuration { get; set; }
    }

    private readonly record struct ActiveTreatment(
        ResourceId DoctorId,
        ResourceId? AssistingNurseId,
        DateTimeOffset StartedAt);
}

