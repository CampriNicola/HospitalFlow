using System;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Scheduling.Diagnostics;

namespace HospitalFlow.Scheduling.Exceptions;

/// <summary>
/// Eccezione emessa quando un'operazione sulla pipeline di scheduling viola
/// una regola di correttezza concorrente o di stato.
/// </summary>
public sealed class SchedulingException : Exception
{
    public SchedulingException(
        SchedulingErrorReason reason,
        string message,
        PatientId? patientId = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = reason;
        PatientId = patientId;
    }

    public SchedulingErrorReason Reason { get; }

    public PatientId? PatientId { get; }
}

