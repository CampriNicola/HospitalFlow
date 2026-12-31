using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Telemetry.Aggregation;
using HospitalFlow.Telemetry.Contracts;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry;

/// <summary>
/// Entry-point del layer <c>Telemetry</c>.
/// Riceve tutti i Domain Event in modo non bloccante tramite un <see cref="Channel{T}"/>
/// dedicato (multi-writer, single-reader), li aggrega in background senza bloccare i worker
/// sanitari e produce il <see cref="DailyReport"/> finale immutabile e privo di formattazione.
/// Unica dipendenza di progetto: <c>HospitalFlow.Domain</c>.
/// </summary>
public sealed class TelemetryService :
    ITelemetryEventPublisher,
    ITelemetryLifecycle,
    ITelemetryReportProvider,
    IDisposable
{
    private readonly Channel<IDomainEvent> _channel;
    private readonly TelemetryAggregator _aggregator;
    private readonly Lock _lifecycleLock = new();

    private Task? _consumerTask;
    private bool _disposed;

    public TelemetryService(IReadOnlyDictionary<TriageCode, TimeSpan>? criticalWaitThresholds = null)
    {
        _channel = Channel.CreateUnbounded<IDomainEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });

        _aggregator = new TelemetryAggregator(criticalWaitThresholds);
    }

    /// <inheritdoc />
    public bool TryPublish(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (_disposed)
        {
            return false;
        }

        return _channel.Writer.TryWrite(domainEvent);
    }

    /// <inheritdoc />
    public void Start(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_lifecycleLock)
        {
            if (_consumerTask is not null)
            {
                return;
            }

            _consumerTask = ConsumeEventsAsync(cancellationToken);
        }
    }

    /// <inheritdoc />
    public async Task CompleteAndDrainAsync(CancellationToken cancellationToken = default)
    {
        _channel.Writer.TryComplete();

        Task? consumerTask;
        lock (_lifecycleLock)
        {
            consumerTask = _consumerTask;
        }

        if (consumerTask is not null)
        {
            await consumerTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        DrainRemainingSync();
    }

    /// <inheritdoc />
    public DailyReport GetReport()
    {
        DrainRemainingSyncIfCompleted();
        return _aggregator.BuildReport();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _channel.Writer.TryComplete();
    }

    private async Task ConsumeEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var domainEvent in _channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                _aggregator.Apply(domainEvent);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // La cancellazione cooperativa interrompe la lettura asincrona;
            // eventuali eventi residui vengono comunque drenati in CompleteAndDrainAsync.
        }
    }

    private void DrainRemainingSync()
    {
        while (_channel.Reader.TryRead(out var pendingEvent))
        {
            _aggregator.Apply(pendingEvent);
        }
    }

    private void DrainRemainingSyncIfCompleted()
    {
        if (_channel.Reader.Completion.IsCompleted)
        {
            DrainRemainingSync();
        }
    }
}

