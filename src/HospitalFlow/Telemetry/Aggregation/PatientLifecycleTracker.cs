using System.Collections.Generic;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Aggregation;

/// <summary>
/// Traccia lo stato più recente di ciascun paziente a partire dai Domain Event ricevuti,
/// garantendo conteggi esatti dei volumi e la verifica dell'invariante di conservazione.
/// </summary>
internal sealed class PatientLifecycleTracker
{
    private readonly Dictionary<PatientId, PatientStatus> _statuses = [];
    private readonly HashSet<PatientId> _admittedPatients = [];
    private readonly HashSet<PatientId> _promotedPatients = [];

    public int GeneratedCount { get; private set; }
    public int AdmittedCount => _admittedPatients.Count;
    public int DistinctPromotedCount => _promotedPatients.Count;

    public void RecordArrived(PatientId patientId)
    {
        if (_statuses.TryAdd(patientId, PatientStatus.Arrived))
        {
            GeneratedCount++;
        }
    }

    public void RecordAdmitted(PatientId patientId)
    {
        _admittedPatients.Add(patientId);
        EnsureTrackedAsGenerated(patientId);

        if (!IsTerminal(patientId))
        {
            _statuses[patientId] = PatientStatus.InWaitingRoom;
        }
    }

    public void RecordDiverted(PatientId patientId)
    {
        EnsureTrackedAsGenerated(patientId);
        _statuses[patientId] = PatientStatus.Diverted;
    }

    public void RecordTriageCompleted(PatientId patientId)
    {
        EnsureTrackedAsGenerated(patientId);
        if (!IsTerminal(patientId))
        {
            _statuses[patientId] = PatientStatus.InMedicalQueue;
        }
    }

    public void RecordPromoted(PatientId patientId)
    {
        EnsureTrackedAsGenerated(patientId);
        _promotedPatients.Add(patientId);
    }

    public void RecordTreatmentStarted(PatientId patientId)
    {
        EnsureTrackedAsGenerated(patientId);
        if (!IsTerminal(patientId))
        {
            _statuses[patientId] = PatientStatus.InTreatment;
        }
    }

    public void RecordDischarged(PatientId patientId)
    {
        EnsureTrackedAsGenerated(patientId);
        _statuses[patientId] = PatientStatus.Discharged;
    }

    public VolumeMetrics BuildVolumeMetrics()
    {
        var discharged = 0;
        var diverted = 0;
        var remaining = 0;
        var arrivedUnprocessed = 0;
        var inWaitingRoom = 0;
        var inMedicalQueue = 0;
        var inTreatment = 0;

        foreach (var status in _statuses.Values)
        {
            switch (status)
            {
                case PatientStatus.Discharged:
                    discharged++;
                    break;
                case PatientStatus.Diverted:
                    diverted++;
                    break;
                case PatientStatus.Arrived:
                    remaining++;
                    arrivedUnprocessed++;
                    break;
                case PatientStatus.InWaitingRoom:
                case PatientStatus.InTriage:
                    remaining++;
                    inWaitingRoom++;
                    break;
                case PatientStatus.InMedicalQueue:
                    remaining++;
                    inMedicalQueue++;
                    break;
                case PatientStatus.InTreatment:
                    remaining++;
                    inTreatment++;
                    break;
            }
        }

        return new VolumeMetrics(
            GeneratedCount: GeneratedCount,
            AdmittedCount: AdmittedCount,
            DischargedCount: discharged,
            DivertedCount: diverted,
            RemainingCount: remaining,
            ArrivedUnprocessedRemaining: arrivedUnprocessed,
            InWaitingRoomRemaining: inWaitingRoom,
            InMedicalQueueRemaining: inMedicalQueue,
            InTreatmentRemaining: inTreatment);
    }

    private void EnsureTrackedAsGenerated(PatientId patientId)
    {
        if (_statuses.TryAdd(patientId, PatientStatus.Arrived))
        {
            GeneratedCount++;
        }
    }

    private bool IsTerminal(PatientId patientId) =>
        _statuses.TryGetValue(patientId, out var status) &&
        status is PatientStatus.Discharged or PatientStatus.Diverted;
}

