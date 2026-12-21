using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.Treatments.ValueObjects;

namespace HospitalFlow.Domain.Staffing.Entities;

/// <summary>
/// Entità che rappresenta un medico dedicato allo stadio di visita, trattamento e dimissione.
/// </summary>
public sealed class Doctor : HealthcareStaff
{
    public Doctor(ResourceId id, string name, DateTimeOffset availableSince)
        : base(id, name, availableSince)
    {
    }

    public Treatment StartTreatment(Patient patient, DateTimeOffset startedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);

        EnsureCanAssign(startedAt);
        patient.EnsureCanStartTreatment(startedAt);

        Assign(patient.Id, startedAt);
        return patient.StartTreatment(Id, startedAt);
    }

    public Discharge CompleteTreatmentAndDischarge(Patient patient, DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);

        EnsureCanRelease(patient.Id, completedAt);
        patient.EnsureCanCompleteTreatmentAndDischarge(Id, completedAt, assistingNurseId: null);

        var discharge = patient.CompleteTreatmentAndDischarge(Id, completedAt, assistingNurseId: null);
        Release(patient.Id, completedAt);

        return discharge;
    }

    internal void EnsureCanAssignForTreatment(DateTimeOffset startedAt) =>
        EnsureCanAssign(startedAt);

    internal void AssignForTreatment(PatientId patientId, DateTimeOffset startedAt) =>
        Assign(patientId, startedAt);

    internal void EnsureCanReleaseFromTreatment(PatientId patientId, DateTimeOffset completedAt) =>
        EnsureCanRelease(patientId, completedAt);

    internal void ReleaseFromTreatment(PatientId patientId, DateTimeOffset completedAt) =>
        Release(patientId, completedAt);
}

