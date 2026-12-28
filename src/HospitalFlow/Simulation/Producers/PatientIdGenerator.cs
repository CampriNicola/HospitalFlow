using System.Threading;
using HospitalFlow.Domain.Patients.ValueObjects;

namespace HospitalFlow.Simulation.Producers;

/// <summary>
/// Generatore thread-safe di identificativi univoci <see cref="PatientId"/>.
/// </summary>
public sealed class PatientIdGenerator
{
    private int _currentId;

    public PatientId NextId()
    {
        var value = Interlocked.Increment(ref _currentId);
        return new PatientId(value);
    }
}

