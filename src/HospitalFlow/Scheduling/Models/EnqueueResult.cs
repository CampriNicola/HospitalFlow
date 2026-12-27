using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Scheduling.Diagnostics;

namespace HospitalFlow.Scheduling.Models;

/// <summary>
/// Esito esplicito di un tentativo di accodamento nello scheduler.
/// Evita eccezioni sui percorsi attesi di contesa o chiusura ordinata.
/// </summary>
public sealed record EnqueueResult
{
    private EnqueueResult(
        bool succeeded,
        SchedulingErrorReason? failureReason,
        string? message,
        long? sequenceNumber,
        TriageCode? priorityCode)
    {
        Succeeded = succeeded;
        FailureReason = failureReason;
        Message = message;
        SequenceNumber = sequenceNumber;
        PriorityCode = priorityCode;
    }

    public bool Succeeded { get; }

    public SchedulingErrorReason? FailureReason { get; }

    public string? Message { get; }

    public long? SequenceNumber { get; }

    public TriageCode? PriorityCode { get; }

    public static EnqueueResult Success(long sequenceNumber, TriageCode priorityCode) =>
        new(true, null, null, sequenceNumber, priorityCode);

    public static EnqueueResult Failure(SchedulingErrorReason reason, string message) =>
        new(false, reason, message, null, null);
}

