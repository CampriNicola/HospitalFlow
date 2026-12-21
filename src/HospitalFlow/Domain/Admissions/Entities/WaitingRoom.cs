using System;
using System.Collections.Generic;
using HospitalFlow.Domain.Admissions.Policies;
using HospitalFlow.Domain.Admissions.ValueObjects;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Exceptions;

namespace HospitalFlow.Domain.Admissions.Entities;

/// <summary>
/// Aggregate Root puro che modella la sala d'attesa a capacità limitata (N)
/// e applica la politica di ammissione/overflow configurata.
/// La sincronizzazione concorrente appartiene agli stadi asincroni in Simulation.
/// </summary>
public sealed class WaitingRoom
{
    private readonly IAdmissionPolicy _admissionPolicy;
    private readonly LinkedList<PatientId> _occupants = [];
    private readonly Dictionary<PatientId, LinkedListNode<PatientId>> _occupantsById = [];

    public WaitingRoom(int capacity, IAdmissionPolicy admissionPolicy)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                "La capienza della sala d'attesa deve essere strettamente positiva.");
        }

        ArgumentNullException.ThrowIfNull(admissionPolicy);

        Capacity = capacity;
        _admissionPolicy = admissionPolicy;
    }

    public int Capacity { get; }

    public int CurrentOccupancy => _occupants.Count;

    public int MaxOccupancyObserved { get; private set; }

    public bool IsFull => CurrentOccupancy >= Capacity;

    public bool CanAdmit => CurrentOccupancy < Capacity;

    public IReadOnlyCollection<PatientId> Occupants => Array.AsReadOnly([.. _occupants]);

    public bool Contains(PatientId patientId) => _occupantsById.ContainsKey(patientId);

    public Admission Admit(Patient patient, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(patient);

        if (_occupantsById.ContainsKey(patient.Id))
        {
            throw new DomainInvariantException(
                $"Il paziente {patient.Id} è già presente nella sala d'attesa.");
        }

        var outcome = _admissionPolicy.Evaluate(_occupants.Count, Capacity);

        if (outcome == AdmissionOutcome.Admitted)
        {
            if (IsFull)
            {
                throw new DomainInvariantException(
                    $"La politica di ammissione ha violato la capienza massima ({Capacity}) della sala d'attesa.");
            }

            patient.EnsureCanAdmitToWaitingRoom(occurredAt);
            patient.AdmitToWaitingRoom(occurredAt);

            var node = _occupants.AddLast(patient.Id);
            _occupantsById.Add(patient.Id, node);

            if (_occupants.Count > MaxOccupancyObserved)
            {
                MaxOccupancyObserved = _occupants.Count;
            }

            return Admission.Admitted(patient.Id, occurredAt);
        }

        if (outcome == AdmissionOutcome.Diverted)
        {
            patient.EnsureCanDivert(occurredAt);
            patient.Divert(occurredAt);

            return Admission.Diverted(patient.Id, occurredAt, "Sala d'attesa piena.");
        }

        if (outcome == AdmissionOutcome.Wait)
        {
            patient.EnsureCanAdmitToWaitingRoom(occurredAt);

            return Admission.Waiting(
                patient.Id,
                occurredAt,
                "Sala d'attesa piena: in attesa di posto disponibile (backpressure).");
        }

        throw new DomainInvariantException($"Esito di ammissione non supportato: {outcome}.");
    }

    /// <summary>
    /// Rimuove ed estrae in ordine FIFO il prossimo paziente in sala d'attesa, se presente.
    /// </summary>
    public bool TryReleaseNext(out PatientId patientId)
    {
        if (_occupants.First is null)
        {
            patientId = default;
            return false;
        }

        var node = _occupants.First;
        patientId = node.Value;
        _occupants.RemoveFirst();
        _occupantsById.Remove(patientId);
        return true;
    }

    /// <summary>
    /// Rimuove un paziente specifico dalla sala d'attesa se presente.
    /// </summary>
    public bool Release(PatientId patientId)
    {
        if (!_occupantsById.TryGetValue(patientId, out var node))
        {
            return false;
        }

        _occupants.Remove(node);
        _occupantsById.Remove(patientId);
        return true;
    }
}
