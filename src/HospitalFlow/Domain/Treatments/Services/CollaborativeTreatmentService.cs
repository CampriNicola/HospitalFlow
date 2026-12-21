using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Shared.Exceptions;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Domain.Treatments.Policies;
using HospitalFlow.Domain.Treatments.ValueObjects;

namespace HospitalFlow.Domain.Treatments.Services;

/// <summary>
/// Domain Service puro per la gestione opzionale dei trattamenti congiunti Medico–Infermiere.
/// Rispetta l'ordinamento globale fisso delle risorse (<see cref="Nurse"/> prima di <see cref="Doctor"/>)
/// e verifica tutte le precondizioni prima di mutare lo stato delle entità, evitando assegnazioni parziali.
/// </summary>
public sealed class CollaborativeTreatmentService
{
    private readonly ITreatmentStaffingPolicy _staffingPolicy;

    public CollaborativeTreatmentService(ITreatmentStaffingPolicy staffingPolicy)
    {
        ArgumentNullException.ThrowIfNull(staffingPolicy);
        _staffingPolicy = staffingPolicy;
    }

    public bool RequiresCollaboration(Patient patient)
    {
        ArgumentNullException.ThrowIfNull(patient);
        return _staffingPolicy.RequiresNurseAssistance(patient.EffectiveCode);
    }

    public Treatment StartCollaborativeTreatment(
        Patient patient,
        Nurse nurse,
        Doctor doctor,
        DateTimeOffset startedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(nurse);
        ArgumentNullException.ThrowIfNull(doctor);

        if (!_staffingPolicy.RequiresNurseAssistance(patient.EffectiveCode))
        {
            throw new DomainInvariantException(
                $"Il paziente {patient.Id} (codice {patient.EffectiveCode}) non richiede collaborazione medico-infermiere secondo la policy corrente.");
        }

        // Ordine globale di acquisizione: Infermiere -> Medico -> Paziente.
        nurse.EnsureCanAssistTreatment(startedAt);
        doctor.EnsureCanAssignForTreatment(startedAt);
        patient.EnsureCanStartTreatment(startedAt);

        nurse.AssignForTreatmentAssistance(patient.Id, startedAt);
        doctor.AssignForTreatment(patient.Id, startedAt);
        return patient.StartTreatment(doctor.Id, startedAt, nurse.Id);
    }

    public Discharge CompleteCollaborativeTreatmentAndDischarge(
        Patient patient,
        Nurse nurse,
        Doctor doctor,
        DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(nurse);
        ArgumentNullException.ThrowIfNull(doctor);

        nurse.EnsureCanCompleteTreatmentAssistance(patient.Id, completedAt);
        doctor.EnsureCanReleaseFromTreatment(patient.Id, completedAt);
        patient.EnsureCanCompleteTreatmentAndDischarge(doctor.Id, completedAt, nurse.Id);

        var discharge = patient.CompleteTreatmentAndDischarge(doctor.Id, completedAt, nurse.Id);
        // Rilascio garantito in ordine inverso rispetto all'acquisizione: Medico -> Infermiere.
        doctor.ReleaseFromTreatment(patient.Id, completedAt);
        nurse.CompleteTreatmentAssistance(patient.Id, completedAt);

        return discharge;
    }
}

