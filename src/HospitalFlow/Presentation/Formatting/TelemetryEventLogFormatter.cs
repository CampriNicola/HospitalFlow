using System;
using System.Collections.Generic;
using HospitalFlow.Domain.Admissions.Events;
using HospitalFlow.Domain.Patients.Events;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.Treatments.Events;
using HospitalFlow.Domain.TriageAndPriority.Events;
using HospitalFlow.Presentation.Console;
using HospitalFlow.Presentation.Contracts;

namespace HospitalFlow.Presentation.Formatting;

/// <summary>
/// Formatta ciascuno dei 7 Domain Event di HospitalFlow in base alla categoria di telemetria
/// (Arrivi, Ammissioni, Dirottamenti, Triage, Aging, Trattamento, Dimissioni)
/// producendo righe chiare e immediatamente comprensibili anche a non addetti ai lavori.
/// </summary>
public sealed class TelemetryEventLogFormatter : IEventLogFormatter
{
    public IReadOnlyList<ConsoleLineSegment> Format(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var timePrefix = new ConsoleLineSegment($"[{FormattingHelpers.FormatTimestamp(domainEvent.OccurredAt)}] ", ConsoleColor.DarkGray);

        return domainEvent switch
        {
            PatientArrived arrived =>
            [
                timePrefix,
                new("[ARRIVO     ] ", ConsoleColor.Cyan),
                new($"Paziente #{arrived.PatientId.Value} arrivato — codice iniziale "),
                new(DomainLabelFormatter.ToDisplayName(arrived.InitialCode), DomainLabelFormatter.ToColor(arrived.InitialCode)),
                new($" (triage ~{FormattingHelpers.FormatDuration(arrived.EstimatedDurations.TriageDuration)}, visita ~{FormattingHelpers.FormatDuration(arrived.EstimatedDurations.TreatmentDuration)})", ConsoleColor.DarkGray)
            ],

            PatientAdmitted admitted =>
            [
                timePrefix,
                new("[AMMISSIONE ] ", ConsoleColor.Green),
                new($"Paziente #{admitted.PatientId.Value} ammesso in sala d'attesa "),
                new($"({admitted.CurrentOccupancy}/{admitted.Capacity} posti occupati)", ConsoleColor.DarkGray)
            ],

            PatientDiverted diverted =>
            [
                timePrefix,
                new("[DIROTTATO  ] ", ConsoleColor.Red),
                new($"Paziente #{diverted.PatientId.Value} dirottato — codice "),
                new(DomainLabelFormatter.ToDisplayName(diverted.InitialCode), DomainLabelFormatter.ToColor(diverted.InitialCode)),
                new($" ({diverted.Reason})", ConsoleColor.DarkGray)
            ],

            TriageCompleted triage =>
            [
                timePrefix,
                new("[TRIAGE     ] ", ConsoleColor.Blue),
                new($"Paziente #{triage.PatientId.Value} valutato da Infermiere #{triage.NurseId.Value} in {FormattingHelpers.FormatDuration(triage.Duration)} — "),
                new(DomainLabelFormatter.ToDisplayName(triage.InitialCode), DomainLabelFormatter.ToColor(triage.InitialCode)),
                new(" -> "),
                new(DomainLabelFormatter.ToDisplayName(triage.AssignedCode), DomainLabelFormatter.ToColor(triage.AssignedCode))
            ],

            PatientPriorityPromoted promoted =>
            [
                timePrefix,
                new("[AGING      ] ", ConsoleColor.Yellow),
                new($"Paziente #{promoted.PatientId.Value} promosso "),
                new(DomainLabelFormatter.ToDisplayName(promoted.FromCode), DomainLabelFormatter.ToColor(promoted.FromCode)),
                new(" -> "),
                new(DomainLabelFormatter.ToDisplayName(promoted.ToCode), DomainLabelFormatter.ToColor(promoted.ToCode)),
                new($" (promozione n. {promoted.PromotionCount})", ConsoleColor.DarkGray)
            ],

            TreatmentStarted started => FormatTreatmentStarted(timePrefix, started),

            PatientDischarged discharged =>
            [
                timePrefix,
                new("[DIMISSIONE ] ", ConsoleColor.Green),
                new($"Paziente #{discharged.PatientId.Value} dimesso da Medico #{discharged.DoctorId.Value} — "),
                new(DomainLabelFormatter.ToDisplayName(discharged.FinalCode), DomainLabelFormatter.ToColor(discharged.FinalCode)),
                new($" (permanenza {FormattingHelpers.FormatDuration(discharged.TotalStayDuration)}, promozioni {discharged.PromotionCount})", ConsoleColor.DarkGray)
            ],

            _ =>
            [
                timePrefix,
                new("[EVENTO     ] ", ConsoleColor.Gray),
                new(domainEvent.GetType().Name)
            ]
        };
    }

    private static IReadOnlyList<ConsoleLineSegment> FormatTreatmentStarted(
        ConsoleLineSegment timePrefix,
        TreatmentStarted started)
    {
        var staffText = started.AssistingNurseId.HasValue
            ? $"Medico #{started.DoctorId.Value} + Infermiere #{started.AssistingNurseId.Value.Value}"
            : $"Medico #{started.DoctorId.Value}";

        return
        [
            timePrefix,
            new("[VISITA     ] ", ConsoleColor.Magenta),
            new($"Paziente #{started.PatientId.Value} preso in carico da {staffText} — codice "),
            new(DomainLabelFormatter.ToDisplayName(started.EffectiveCode), DomainLabelFormatter.ToColor(started.EffectiveCode)),
            new($" (attesa in coda {FormattingHelpers.FormatDuration(started.QueueWaitDuration)})", ConsoleColor.DarkGray)
        ];
    }
}

