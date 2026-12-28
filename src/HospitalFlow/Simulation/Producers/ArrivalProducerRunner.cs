using System;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.Events;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Producers;

/// <summary>
/// Esegue un singolo produttore asincrono di pazienti che rispetta la durata della giornata simulata,
/// registra ogni paziente generato, emette <see cref="PatientArrived"/> e lo instrada verso la sala d'attesa.
/// </summary>
public sealed class ArrivalProducerRunner
{
    private readonly IPatientArrivalGenerator _generator;
    private readonly IWaitingRoomBuffer _waitingRoom;
    private readonly TimeConfiguration _timeConfiguration;
    private readonly TimeProvider _timeProvider;
    private readonly IDomainEventSink _eventSink;
    private readonly Action<Patient> _onPatientGenerated;

    public ArrivalProducerRunner(
        IPatientArrivalGenerator generator,
        IWaitingRoomBuffer waitingRoom,
        TimeConfiguration timeConfiguration,
        TimeProvider timeProvider,
        IDomainEventSink eventSink,
        Action<Patient> onPatientGenerated)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(waitingRoom);
        ArgumentNullException.ThrowIfNull(timeConfiguration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(eventSink);
        ArgumentNullException.ThrowIfNull(onPatientGenerated);

        _generator = generator;
        _waitingRoom = waitingRoom;
        _timeConfiguration = timeConfiguration;
        _timeProvider = timeProvider;
        _eventSink = eventSink;
        _onPatientGenerated = onPatientGenerated;
    }

    /// <summary>
    /// Esegue il ciclo di produzione finché <paramref name="stopGeneratingToken"/> non viene cancellato
    /// (fine giornata simulata o arresto esterno) oppure finché la sala d'attesa non viene chiusa.
    /// Le operazioni di ammissione già avviate usano <paramref name="hardCancellationToken"/> per evitare
    /// perdite di pazienti allo scadere della finestra di arrivi.
    /// </summary>
    public async Task RunAsync(
        CancellationToken stopGeneratingToken,
        CancellationToken hardCancellationToken)
    {
        while (!stopGeneratingToken.IsCancellationRequested && !_waitingRoom.IsCompleted)
        {
            var simulatedDelay = _generator.NextArrivalDelay();
            var realDelay = _timeConfiguration.ToRealDuration(simulatedDelay);

            if (realDelay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(realDelay, _timeProvider, stopGeneratingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stopGeneratingToken.IsCancellationRequested)
                {
                    break;
                }
            }

            if (stopGeneratingToken.IsCancellationRequested || _waitingRoom.IsCompleted)
            {
                break;
            }

            var arrivedAt = _timeProvider.GetUtcNow();
            var patient = _generator.CreatePatient(arrivedAt);

            _onPatientGenerated(patient);

            _eventSink.Publish(new PatientArrived(
                patient.Id,
                patient.InitialCode,
                patient.EstimatedDurations,
                arrivedAt));

            var admission = await _waitingRoom.AdmitAsync(patient, hardCancellationToken).ConfigureAwait(false);
            if (admission.BufferCompleted)
            {
                break;
            }
        }
    }
}

