using System;
using HospitalFlow.Domain.Patients.Entities;

namespace HospitalFlow.Simulation.Contracts;

/// <summary>
/// Strategia astratta (OCP/DIP) per generare pazienti e il relativo intervallo di arrivo.
/// Permette di estendere facilmente la pipeline con nuovi profili (costanti, picchi, ambulanze).
/// </summary>
public interface IPatientArrivalGenerator
{
    /// <summary>
    /// Restituisce il tempo simulato da attendere prima del prossimo arrivo.
    /// </summary>
    TimeSpan NextArrivalDelay();

    /// <summary>
    /// Crea un nuovo paziente nello stato <c>Arrived</c> all'istante simulato specificato.
    /// </summary>
    Patient CreatePatient(DateTimeOffset arrivedAt);
}

