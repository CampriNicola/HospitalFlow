using System;
using System.Collections.Generic;
using System.Threading;
using HospitalFlow.Domain.Admissions.Events;
using HospitalFlow.Domain.Patients.Events;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.Treatments.Events;
using HospitalFlow.Domain.TriageAndPriority.Events;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Aggregation;

/// <summary>
/// Aggregatore thread-safe dei Domain Event ricevuti dal canale di telemetria.
/// Le sezioni critiche proteggono esclusivamente brevi aggiornamenti in memoria e
/// la costruzione immutabile del <see cref="DailyReport"/> (mai mantenute attraverso <c>await</c>).
/// </summary>
internal sealed class TelemetryAggregator
{
    private readonly Lock _syncRoot = new();
    private readonly PatientLifecycleTracker _lifecycleTracker = new();
    private readonly CodeMetricsAccumulator _codeMetrics;
    private readonly ResourceMetricsAccumulator _resourceMetrics = new();

    private DateTimeOffset? _firstEventAt;
    private DateTimeOffset? _lastEventAt;
    private long _processedEventCount;

    public TelemetryAggregator(IReadOnlyDictionary<TriageCode, TimeSpan>? criticalWaitThresholds = null)
    {
        _codeMetrics = new CodeMetricsAccumulator(criticalWaitThresholds);
    }

    public void Apply(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        lock (_syncRoot)
        {
            UpdateObservationWindow(domainEvent.OccurredAt);
            _processedEventCount++;

            switch (domainEvent)
            {
                case PatientArrived arrived:
                    _lifecycleTracker.RecordArrived(arrived.PatientId);
                    _codeMetrics.RecordArrived(arrived.InitialCode);
                    break;

                case PatientAdmitted admitted:
                    _lifecycleTracker.RecordAdmitted(admitted.PatientId);
                    _resourceMetrics.RecordAdmitted(admitted.CurrentOccupancy, admitted.Capacity);
                    break;

                case PatientDiverted diverted:
                    _lifecycleTracker.RecordDiverted(diverted.PatientId);
                    _codeMetrics.RecordDiverted(diverted.InitialCode);
                    break;

                case TriageCompleted triageCompleted:
                    _lifecycleTracker.RecordTriageCompleted(triageCompleted.PatientId);
                    _resourceMetrics.RecordTriageCompleted(triageCompleted.NurseId, triageCompleted.Duration);
                    break;

                case PatientPriorityPromoted promoted:
                    _lifecycleTracker.RecordPromoted(promoted.PatientId);
                    _codeMetrics.RecordPromoted(promoted.FromCode, promoted.ToCode);
                    break;

                case TreatmentStarted treatmentStarted:
                    _lifecycleTracker.RecordTreatmentStarted(treatmentStarted.PatientId);
                    _codeMetrics.RecordQueueWait(treatmentStarted.EffectiveCode, treatmentStarted.QueueWaitDuration);
                    _resourceMetrics.RecordTreatmentStarted(
                        treatmentStarted.PatientId,
                        treatmentStarted.DoctorId,
                        treatmentStarted.AssistingNurseId,
                        treatmentStarted.OccurredAt);
                    break;

                case PatientDischarged discharged:
                    _lifecycleTracker.RecordDischarged(discharged.PatientId);
                    _codeMetrics.RecordDischarged(
                        discharged.InitialCode,
                        discharged.FinalCode,
                        discharged.TotalStayDuration);
                    _resourceMetrics.RecordDischarged(
                        discharged.PatientId,
                        discharged.DoctorId,
                        discharged.OccurredAt);
                    break;
            }
        }
    }

    public DailyReport BuildReport()
    {
        lock (_syncRoot)
        {
            var observedDuration = _firstEventAt.HasValue && _lastEventAt.HasValue
                ? _lastEventAt.Value - _firstEventAt.Value
                : TimeSpan.Zero;

            if (observedDuration < TimeSpan.Zero)
            {
                observedDuration = TimeSpan.Zero;
            }

            var volumes = _lifecycleTracker.BuildVolumeMetrics();
            var metricsByCode = _codeMetrics.BuildSnapshot();
            var starvation = new StarvationMetrics(
                TotalAgingPromotions: _codeMetrics.TotalPromotions,
                DistinctPromotedPatients: _lifecycleTracker.DistinctPromotedCount,
                CriticalWaitThresholdExceedances: _codeMetrics.CriticalWaitThresholdExceedances,
                UnservedPatientsAtEnd: volumes.RemainingCount);
            var resources = _resourceMetrics.BuildSnapshot(observedDuration, _lastEventAt);
            var diagnostics = DiagnosticAnalyzer.Analyze(volumes, starvation, resources);

            return new DailyReport(
                FirstEventAt: _firstEventAt,
                LastEventAt: _lastEventAt,
                ObservedDuration: observedDuration,
                ProcessedEventCount: _processedEventCount,
                Volumes: volumes,
                MetricsByCode: metricsByCode,
                Starvation: starvation,
                ResourceEfficiency: resources,
                Diagnostics: diagnostics);
        }
    }

    private void UpdateObservationWindow(DateTimeOffset occurredAt)
    {
        if (!_firstEventAt.HasValue || occurredAt < _firstEventAt.Value)
        {
            _firstEventAt = occurredAt;
        }

        if (!_lastEventAt.HasValue || occurredAt > _lastEventAt.Value)
        {
            _lastEventAt = occurredAt;
        }
    }
}

