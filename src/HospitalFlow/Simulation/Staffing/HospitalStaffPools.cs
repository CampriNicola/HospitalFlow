using System;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Staffing;

/// <summary>
/// Lease composito per un trattamento che può coinvolgere solo un medico
/// oppure medico e infermiere. Rilascia le risorse sempre in ordine inverso
/// rispetto all'acquisizione (<see cref="Doctor"/> -&gt; <see cref="Nurse"/>).
/// </summary>
public sealed class TreatmentStaffLease : IDisposable
{
    private readonly StaffLease<Doctor> _doctorLease;
    private readonly StaffLease<Nurse>? _nurseLease;

    internal TreatmentStaffLease(
        StaffLease<Doctor> doctorLease,
        StaffLease<Nurse>? nurseLease)
    {
        ArgumentNullException.ThrowIfNull(doctorLease);
        _doctorLease = doctorLease;
        _nurseLease = nurseLease;
    }

    public Doctor Doctor => _doctorLease.Staff;

    public Nurse? AssistingNurse => _nurseLease?.Staff;

    public void Dispose()
    {
        // Ordine inverso rispetto all'acquisizione globale (Nurse -> Doctor).
        try
        {
            _doctorLease.Dispose();
        }
        finally
        {
            _nurseLease?.Dispose();
        }
    }
}

/// <summary>
/// Coordinatore dei pool di infermieri e medici.
/// Impone l'ordinamento globale fisso <see cref="Nurse"/> -&gt; <see cref="Doctor"/>
/// per i casi collaborativi, prevenendo deadlock da attesa circolare.
/// </summary>
public sealed class HospitalStaffPools
{
    public HospitalStaffPools(
        IStaffPool<Nurse> nurses,
        IStaffPool<Doctor> doctors)
    {
        ArgumentNullException.ThrowIfNull(nurses);
        ArgumentNullException.ThrowIfNull(doctors);

        Nurses = nurses;
        Doctors = doctors;
    }

    public IStaffPool<Nurse> Nurses { get; }

    public IStaffPool<Doctor> Doctors { get; }

    /// <summary>
    /// Acquisisce le risorse necessarie rispettando l'ordine globale <c>Nurse -&gt; Doctor</c>.
    /// In caso di eccezione o cancellazione durante la seconda acquisizione,
    /// l'infermiere viene rilasciato immediatamente.
    /// </summary>
    public async ValueTask<TreatmentStaffLease> AcquireForTreatmentAsync(
        bool requiresNurseAssistance,
        CancellationToken cancellationToken)
    {
        StaffLease<Nurse>? nurseLease = null;

        try
        {
            if (requiresNurseAssistance)
            {
                nurseLease = await Nurses.AcquireAsync(cancellationToken).ConfigureAwait(false);
            }

            var doctorLease = await Doctors.AcquireAsync(cancellationToken).ConfigureAwait(false);
            return new TreatmentStaffLease(doctorLease, nurseLease);
        }
        catch
        {
            nurseLease?.Dispose();
            throw;
        }
    }
}

