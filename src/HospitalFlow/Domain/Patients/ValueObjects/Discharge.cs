using System;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Domain.Patients.ValueObjects;

/// <summary>
/// Record immutabile della dimissione di un paziente al termine del trattamento.
/// </summary>
public sealed record Discharge
{
    public Discharge(
        PatientId patientId,
        TriageCode initialCode,
        TriageCode finalCode,
        DateTimeOffset arrivedAt,
        DateTimeOffset dischargedAt,
        int promotionCount)
    {
        if (dischargedAt < arrivedAt)
        {
            throw new ArgumentException(
                "L'istante di dimissione non può precedere l'istante di arrivo.",
                nameof(dischargedAt));
        }

        if (promotionCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(promotionCount),
                promotionCount,
                "Il numero di promozioni da aging non può essere negativo.");
        }

        PatientId = patientId;
        InitialCode = initialCode;
        FinalCode = finalCode;
        ArrivedAt = arrivedAt;
        DischargedAt = dischargedAt;
        PromotionCount = promotionCount;
    }

    public PatientId PatientId { get; }

    public TriageCode InitialCode { get; }

    public TriageCode FinalCode { get; }

    public DateTimeOffset ArrivedAt { get; }

    public DateTimeOffset DischargedAt { get; }

    public int PromotionCount { get; }

    public TimeSpan TotalStayDuration => DischargedAt - ArrivedAt;
}

