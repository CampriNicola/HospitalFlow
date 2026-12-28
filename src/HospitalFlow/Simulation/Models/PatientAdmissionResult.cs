using HospitalFlow.Domain.Admissions.ValueObjects;

namespace HospitalFlow.Simulation.Models;

/// <summary>
/// Esito operativo dell'operazione asincrona di ammissione nella sala d'attesa.
/// </summary>
public readonly record struct PatientAdmissionResult(
    bool Succeeded,
    AdmissionOutcome Outcome,
    bool BufferCompleted,
    int CurrentOccupancy,
    int Capacity,
    string? Reason = null)
{
    public static PatientAdmissionResult Admitted(int currentOccupancy, int capacity) =>
        new(true, AdmissionOutcome.Admitted, false, currentOccupancy, capacity);

    public static PatientAdmissionResult Diverted(int currentOccupancy, int capacity, string reason) =>
        new(false, AdmissionOutcome.Diverted, false, currentOccupancy, capacity, reason);

    public static PatientAdmissionResult Closed(int currentOccupancy, int capacity) =>
        new(false, AdmissionOutcome.Wait, true, currentOccupancy, capacity, "Sala d'attesa chiusa ai nuovi ingressi.");
}

