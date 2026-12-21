namespace HospitalFlow.Domain.Patients.ValueObjects;

/// <summary>
/// Stati ammessi nel ciclo di vita del paziente all'interno del pronto soccorso.
/// </summary>
public enum PatientStatus
{
    Arrived,
    InWaitingRoom,
    InTriage,
    InMedicalQueue,
    InTreatment,
    Discharged,
    Diverted
}

