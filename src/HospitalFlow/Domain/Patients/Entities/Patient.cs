using System;
using System.Collections.Generic;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Exceptions;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.Treatments.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.Policies;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Patients.Entities;

/// <summary>
/// Aggregate Root che rappresenta un paziente e protegge il proprio ciclo di vita:
/// Arrived -> InWaitingRoom -> InTriage -> InMedicalQueue -> InTreatment -> Discharged
/// (oppure Arrived -> Diverted in caso di sala d'attesa piena).
/// </summary>
public sealed class Patient
{
    private readonly List<AgingPromotion> _promotions = [];
    private ResourceId? _triageNurseId;
    private DateTimeOffset? _triageStartedAt;

    public Patient(
        PatientId id,
        DateTimeOffset arrivedAt,
        TriageCode initialCode,
        CareDurations estimatedDurations)
    {
        if (!Enum.IsDefined(initialCode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialCode),
                initialCode,
                "Codice di triage non valido.");
        }

        Id = id;
        ArrivedAt = arrivedAt;
        InitialCode = initialCode;
        EffectiveCode = initialCode;
        EstimatedDurations = estimatedDurations;
        Status = PatientStatus.Arrived;
    }

    public PatientId Id { get; }

    public DateTimeOffset ArrivedAt { get; }

    public TriageCode InitialCode { get; }

    public TriageCode EffectiveCode { get; private set; }

    public CareDurations EstimatedDurations { get; }

    public PatientStatus Status { get; private set; }

    public DateTimeOffset? AdmittedAt { get; private set; }

    public DateTimeOffset? DivertedAt { get; private set; }

    public DateTimeOffset? EnteredMedicalQueueAt { get; private set; }

    public DateTimeOffset? LastPriorityUpdatedAt { get; private set; }

    public Triage? TriageRecord { get; private set; }

    public Treatment? TreatmentRecord { get; private set; }

    public Discharge? DischargeRecord { get; private set; }

    public IReadOnlyList<AgingPromotion> Promotions => _promotions;

    public int PromotionCount => _promotions.Count;

    /// <summary>
    /// Restituisce il tempo trascorso in sala d'attesa prima dell'avvio del triage,
    /// oppure fino all'istante indicato se il triage non è ancora iniziato.
    /// </summary>
    public TimeSpan? GetWaitingRoomWaitTime(DateTimeOffset asOf)
    {
        if (AdmittedAt is null)
        {
            return null;
        }

        var end = _triageStartedAt ?? TriageRecord?.StartedAt ?? asOf;
        EnsureTimestampNotBefore(end, AdmittedAt.Value, "calcolo attesa in sala d'attesa");
        return end - AdmittedAt.Value;
    }

    /// <summary>
    /// Restituisce il tempo trascorso in coda medica prima dell'avvio del trattamento,
    /// oppure fino all'istante indicato se il trattamento non è ancora iniziato.
    /// </summary>
    public TimeSpan? GetMedicalQueueWaitTime(DateTimeOffset asOf)
    {
        if (EnteredMedicalQueueAt is null)
        {
            return null;
        }

        var end = TreatmentRecord?.StartedAt ?? asOf;
        EnsureTimestampNotBefore(end, EnteredMedicalQueueAt.Value, "calcolo attesa in coda medica");
        return end - EnteredMedicalQueueAt.Value;
    }

    public void AdmitToWaitingRoom(DateTimeOffset admittedAt)
    {
        EnsureCanAdmitToWaitingRoom(admittedAt);
        AdmittedAt = admittedAt;
        Status = PatientStatus.InWaitingRoom;
    }

    public void Divert(DateTimeOffset divertedAt)
    {
        EnsureCanDivert(divertedAt);
        DivertedAt = divertedAt;
        Status = PatientStatus.Diverted;
    }

    public void StartTriage(ResourceId nurseId, DateTimeOffset startedAt)
    {
        EnsureCanStartTriage(startedAt);
        _triageNurseId = nurseId;
        _triageStartedAt = startedAt;
        Status = PatientStatus.InTriage;
    }

    public Triage CompleteTriage(
        ResourceId nurseId,
        DateTimeOffset completedAt,
        TriageCode? reassessedCode = null)
    {
        EnsureCanCompleteTriage(nurseId, completedAt);

        var finalCode = reassessedCode ?? EffectiveCode;
        if (!Enum.IsDefined(finalCode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(reassessedCode),
                reassessedCode,
                "Codice di triage assegnato non valido.");
        }

        var record = new Triage(
            Id,
            nurseId,
            _triageStartedAt!.Value,
            completedAt,
            finalCode);

        TriageRecord = record;
        EffectiveCode = finalCode;
        EnteredMedicalQueueAt = completedAt;
        LastPriorityUpdatedAt = completedAt;
        _triageNurseId = null;
        _triageStartedAt = null;
        Status = PatientStatus.InMedicalQueue;

        return record;
    }

    public AgingPromotion PromotePriority(TriageCode newCode, DateTimeOffset promotedAt)
    {
        EnsureState(PatientStatus.InMedicalQueue, "promuovere la priorità");

        if (!Enum.IsDefined(newCode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(newCode),
                newCode,
                "Nuovo codice di triage non valido.");
        }

        if (newCode <= EffectiveCode)
        {
            throw new DomainInvariantException(
                $"Il paziente {Id} non può essere promosso da {EffectiveCode} a {newCode}: la nuova priorità deve essere più alta.");
        }

        EnsureTimestampNotBefore(promotedAt, LastPriorityUpdatedAt!.Value, "promozione da aging");

        var promotion = new AgingPromotion(Id, EffectiveCode, newCode, promotedAt);
        _promotions.Add(promotion);
        EffectiveCode = newCode;
        LastPriorityUpdatedAt = promotedAt;

        return promotion;
    }

    public AgingPromotion? ApplyAgingIfEligible(IAgingPolicy agingPolicy, DateTimeOffset currentTime)
    {
        ArgumentNullException.ThrowIfNull(agingPolicy);

        var newCode = agingPolicy.EvaluatePromotion(this, currentTime);
        return newCode is null ? null : PromotePriority(newCode.Value, currentTime);
    }

    public Treatment StartTreatment(
        ResourceId doctorId,
        DateTimeOffset startedAt,
        ResourceId? assistingNurseId = null)
    {
        EnsureCanStartTreatment(startedAt);

        var record = new Treatment(Id, doctorId, startedAt, completedAt: null, assistingNurseId);
        TreatmentRecord = record;
        Status = PatientStatus.InTreatment;

        return record;
    }

    public Discharge CompleteTreatmentAndDischarge(
        ResourceId doctorId,
        DateTimeOffset completedAt,
        ResourceId? assistingNurseId = null)
    {
        EnsureCanCompleteTreatmentAndDischarge(doctorId, completedAt, assistingNurseId);

        var completedTreatment = TreatmentRecord!.Complete(completedAt);
        TreatmentRecord = completedTreatment;

        var discharge = new Discharge(
            Id,
            InitialCode,
            EffectiveCode,
            ArrivedAt,
            completedAt,
            _promotions.Count);

        DischargeRecord = discharge;
        Status = PatientStatus.Discharged;

        return discharge;
    }

    internal void EnsureCanAdmitToWaitingRoom(DateTimeOffset admittedAt)
    {
        EnsureState(PatientStatus.Arrived, "ammettere in sala d'attesa");
        EnsureTimestampNotBefore(admittedAt, ArrivedAt, "ammissione in sala d'attesa");
    }

    internal void EnsureCanDivert(DateTimeOffset divertedAt)
    {
        EnsureState(PatientStatus.Arrived, "dirottare");
        EnsureTimestampNotBefore(divertedAt, ArrivedAt, "dirottamento");
    }

    internal void EnsureCanStartTriage(DateTimeOffset startedAt)
    {
        EnsureState(PatientStatus.InWaitingRoom, "iniziare il triage");
        EnsureTimestampNotBefore(startedAt, AdmittedAt!.Value, "inizio triage");
    }

    internal void EnsureCanCompleteTriage(ResourceId nurseId, DateTimeOffset completedAt)
    {
        EnsureState(PatientStatus.InTriage, "completare il triage");

        if (_triageNurseId != nurseId)
        {
            throw new DomainInvariantException(
                $"Il paziente {Id} è in triage con l'infermiere {_triageNurseId}, non con {nurseId}.");
        }

        EnsureTimestampNotBefore(completedAt, _triageStartedAt!.Value, "fine triage");
    }

    internal void EnsureCanStartTreatment(DateTimeOffset startedAt)
    {
        EnsureState(PatientStatus.InMedicalQueue, "iniziare il trattamento");
        EnsureTimestampNotBefore(startedAt, EnteredMedicalQueueAt!.Value, "inizio trattamento");
    }

    internal void EnsureCanCompleteTreatmentAndDischarge(
        ResourceId doctorId,
        DateTimeOffset completedAt,
        ResourceId? assistingNurseId = null)
    {
        EnsureState(PatientStatus.InTreatment, "completare il trattamento e dimettere");

        if (TreatmentRecord is null || TreatmentRecord.DoctorId != doctorId)
        {
            throw new DomainInvariantException(
                $"Il paziente {Id} è in trattamento con il medico {TreatmentRecord?.DoctorId}, non con {doctorId}.");
        }

        if (TreatmentRecord.AssistingNurseId != assistingNurseId)
        {
            throw new DomainInvariantException(
                $"Incongruenza sull'infermiere di supporto per il paziente {Id}: atteso {TreatmentRecord.AssistingNurseId?.ToString() ?? "nessuno"}, ricevuto {assistingNurseId?.ToString() ?? "nessuno"}.");
        }

        EnsureTimestampNotBefore(completedAt, TreatmentRecord.StartedAt, "dimissione");
    }

    private void EnsureState(PatientStatus expectedStatus, string action)
    {
        if (Status != expectedStatus)
        {
            throw new DomainInvariantException(
                $"Impossibile {action} per il paziente {Id}: stato atteso {expectedStatus}, stato corrente {Status}.");
        }
    }

    private void EnsureTimestampNotBefore(
        DateTimeOffset timestamp,
        DateTimeOffset previousTimestamp,
        string action)
    {
        if (timestamp < previousTimestamp)
        {
            throw new DomainInvariantException(
                $"L'istante di {action} ({timestamp:O}) per il paziente {Id} non può precedere il riferimento precedente ({previousTimestamp:O}).");
        }
    }
}

