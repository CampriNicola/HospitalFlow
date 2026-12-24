using System;
using HospitalFlow.Domain.Admissions.Policies;
using HospitalFlow.Domain.Treatments.Policies;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Configuration;

/// <summary>
/// Opzioni che modificano il comportamento operativo della pipeline asincrona
/// (politica di overflow in sala piena, collaborazione medico-infermiere e drain finale).
/// </summary>
public sealed record PipelineOptions
{
    private readonly WaitingRoomOverflowMode _overflowMode;
    private readonly TriageCode _minimumCollaborativeCode;

    public PipelineOptions(
        WaitingRoomOverflowMode overflowMode = WaitingRoomOverflowMode.ImmediateDiversion,
        bool enableDoctorNurseCollaboration = false,
        TriageCode minimumCollaborativeCode = TriageCode.Red,
        bool drainAdmittedOnShutdown = true)
    {
        if (!Enum.IsDefined(overflowMode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(overflowMode),
                overflowMode,
                "Modalità di overflow della sala d'attesa non valida.");
        }

        if (!Enum.IsDefined(minimumCollaborativeCode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumCollaborativeCode),
                minimumCollaborativeCode,
                "Codice minimo di collaborazione non valido.");
        }

        _overflowMode = overflowMode;
        EnableDoctorNurseCollaboration = enableDoctorNurseCollaboration;
        _minimumCollaborativeCode = minimumCollaborativeCode;
        DrainAdmittedOnShutdown = drainAdmittedOnShutdown;
    }

    /// <summary>
    /// Strategia applicata quando la sala d'attesa raggiunge la capienza massima:
    /// dirottamento immediato oppure attesa (backpressure).
    /// </summary>
    public WaitingRoomOverflowMode OverflowMode
    {
        get => _overflowMode;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(OverflowMode),
                    value,
                    "Modalità di overflow della sala d'attesa non valida.");
            }

            _overflowMode = value;
        }
    }

    /// <summary>
    /// Se abilitata, i trattamenti con codice pari o superiore a <see cref="MinimumCollaborativeCode"/>
    /// richiedono la collaborazione congiunta di infermiere e medico (acquisizione ordinata Nurse -&gt; Doctor).
    /// </summary>
    public bool EnableDoctorNurseCollaboration { get; init; }

    /// <summary>
    /// Livello minimo di urgenza che richiede l'affiancamento dell'infermiere al medico
    /// quando <see cref="EnableDoctorNurseCollaboration"/> è attivo.
    /// </summary>
    public TriageCode MinimumCollaborativeCode
    {
        get => _minimumCollaborativeCode;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(MinimumCollaborativeCode),
                    value,
                    "Codice minimo di collaborazione non valido.");
            }

            _minimumCollaborativeCode = value;
        }
    }

    /// <summary>
    /// Se abilitato, al termine della giornata simulata completa lo smaltimento dei pazienti già ammessi.
    /// </summary>
    public bool DrainAdmittedOnShutdown { get; init; }

    public static PipelineOptions Default { get; } = new();

    public void Validate()
    {
        if (!Enum.IsDefined(_overflowMode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(OverflowMode),
                _overflowMode,
                "Modalità di overflow della sala d'attesa non valida.");
        }

        if (!Enum.IsDefined(_minimumCollaborativeCode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinimumCollaborativeCode),
                _minimumCollaborativeCode,
                "Codice minimo di collaborazione non valido.");
        }
    }

    /// <summary>
    /// Restituisce la politica di ammissione pura corrispondente a <see cref="OverflowMode"/>.
    /// </summary>
    public IAdmissionPolicy CreateAdmissionPolicy() => _overflowMode switch
    {
        WaitingRoomOverflowMode.ImmediateDiversion => new ImmediateDiversionPolicy(),
        WaitingRoomOverflowMode.Backpressure => new BackpressureAdmissionPolicy(),
        _ => throw new InvalidOperationException($"Modalità di overflow non supportata: {_overflowMode}.")
    };

    /// <summary>
    /// Restituisce la politica di staffing pura corrispondente alle opzioni di collaborazione configurate.
    /// </summary>
    public ITreatmentStaffingPolicy CreateStaffingPolicy() =>
        EnableDoctorNurseCollaboration
            ? new CriticalCaseCollaborationPolicy(_minimumCollaborativeCode)
            : new DoctorOnlyStaffingPolicy();
}

