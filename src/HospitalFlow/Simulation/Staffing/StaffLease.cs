using System;
using System.Threading;
using HospitalFlow.Domain.Staffing.Entities;

namespace HospitalFlow.Simulation.Staffing;

/// <summary>
/// Lease esclusivo che garantisce il rilascio singolo e sicuro di una risorsa sanitaria
/// verso il proprio pool di origine anche in presenza di eccezioni o cancellazioni.
/// </summary>
public sealed class StaffLease<TStaff> : IDisposable
    where TStaff : HealthcareStaff
{
    private readonly Action<TStaff> _releaseAction;
    private int _released;

    internal StaffLease(TStaff staff, Action<TStaff> releaseAction)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(releaseAction);

        Staff = staff;
        _releaseAction = releaseAction;
    }

    public TStaff Staff { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            _releaseAction(Staff);
        }
    }
}

