using System;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Staffing.Entities;

/// <summary>
/// Entità che rappresenta un infermiere dedicato allo stadio di triage e stabilizzazione iniziale.
/// </summary>
public sealed class Nurse : HealthcareStaff
{
    public Nurse(ResourceId id, string name, DateTimeOffset availableSince)
        : base(id, name, availableSince)
    {
    }

    public void StartTriage(Patient patient, DateTimeOffset startedAt)
    {
        ArgumentNullException.ThrowIfNull(patient);

        EnsureCanAssign(startedAt);
        patient.EnsureCanStartTriage(startedAt);

        Assign(patient.Id, startedAt);
        patient.StartTriage(Id, startedAt);
    }

    public Triage CompleteTriage(
        Patient patient,
        DateTimeOffset completedAt,
        TriageCode? reassessedCode = null)
    {
        ArgumentNullException.ThrowIfNull(patient);

        EnsureCanRelease(patient.Id, completedAt);
        patient.EnsureCanCompleteTriage(Id, completedAt);

        var triage = patient.CompleteTriage(Id, completedAt, reassessedCode);
        Release(patient.Id, completedAt);

        return triage;
    }

    internal void EnsureCanAssistTreatment(DateTimeOffset startedAt) =>
        EnsureCanAssign(startedAt);

    internal void AssignForTreatmentAssistance(PatientId patientId, DateTimeOffset startedAt) =>
        Assign(patientId, startedAt);

    internal void EnsureCanCompleteTreatmentAssistance(PatientId patientId, DateTimeOffset completedAt) =>
        EnsureCanRelease(patientId, completedAt);

    internal void CompleteTreatmentAssistance(PatientId patientId, DateTimeOffset completedAt) =>
        Release(patientId, completedAt);
}

