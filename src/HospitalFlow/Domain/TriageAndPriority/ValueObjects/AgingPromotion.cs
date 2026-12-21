using System;
using HospitalFlow.Domain.Patients.ValueObjects;

namespace HospitalFlow.Domain.TriageAndPriority.ValueObjects;

/// <summary>
/// Record immutabile di una promozione di priorità applicata per meccanismo di aging.
/// </summary>
public sealed record AgingPromotion
{
    public AgingPromotion(
        PatientId patientId,
        TriageCode fromCode,
        TriageCode toCode,
        DateTimeOffset occurredAt)
    {
        if (toCode <= fromCode)
        {
            throw new ArgumentException(
                $"Una promozione di aging deve aumentare la priorità (da {fromCode} a {toCode}).",
                nameof(toCode));
        }

        PatientId = patientId;
        FromCode = fromCode;
        ToCode = toCode;
        OccurredAt = occurredAt;
    }

    public PatientId PatientId { get; }

    public TriageCode FromCode { get; }

    public TriageCode ToCode { get; }

    public DateTimeOffset OccurredAt { get; }
}

