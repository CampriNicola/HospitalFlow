using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Simulation.Staffing;

namespace HospitalFlow.Simulation.Contracts;

/// <summary>
/// Pool concorrente asincrono per risorse sanitarie a disponibilità limitata.
/// </summary>
public interface IStaffPool<TStaff>
    where TStaff : HealthcareStaff
{
    /// <summary>
    /// Numero totale di risorse gestite dal pool.
    /// </summary>
    int TotalCount { get; }

    /// <summary>
    /// Numero di risorse attualmente disponibili (stima sincronizzata).
    /// </summary>
    int AvailableCount { get; }

    /// <summary>
    /// Acquisisce in modo esclusivo e FIFO una risorsa sanitaria disponibile.
    /// Il rilascio è garantito al dispose del lease restituito.
    /// </summary>
    ValueTask<StaffLease<TStaff>> AcquireAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Restituisce l'elenco immutabile delle risorse gestite (per snapshot/statistiche finali).
    /// </summary>
    IReadOnlyList<TStaff> GetMembers();
}

