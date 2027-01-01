using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Presentation.Console;
using HospitalFlow.Presentation.Contracts;
using HospitalFlow.Presentation.Formatting;
using HospitalFlow.Presentation.Models;
using HospitalFlow.Presentation.Rendering;
using HospitalFlow.Telemetry.Contracts;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation;

/// <summary>
/// Entry-point del layer <c>Presentation</c>.
/// Coordina lo streaming asincrono non bloccante dei log degli eventi, la dashboard periodica
/// alimentata da <see cref="ITelemetryReportProvider"/> e il report finale di fine giornata,
/// delegando ogni scrittura fisica all'unico <see cref="IConsoleWriter"/> serializzato.
/// Dipendenze consentite: <c>HospitalFlow.Telemetry</c> e <c>HospitalFlow.Domain</c>.
/// </summary>
public sealed class ConsolePresentationService :
    IEventLogPresenter,
    IDashboardPresenter,
    IReportPresenter,
    IPresentationLifecycle,
    IDisposable
{
    private readonly PresentationOptions _options;
    private readonly ITelemetryReportProvider _reportProvider;
    private readonly IConsoleWriter _console;
    private readonly IEventLogFormatter _eventLogFormatter;
    private readonly IDashboardPresenter _dashboardRenderer;
    private readonly IReportPresenter _reportRenderer;
    private readonly Channel<IDomainEvent> _eventChannel;
    private readonly Lock _lifecycleLock = new();

    private CancellationTokenSource? _dashboardCts;
    private Task? _eventLogTask;
    private Task? _dashboardTask;
    private bool _disposed;

    public ConsolePresentationService(
        ITelemetryReportProvider reportProvider,
        PresentationOptions? options = null,
        IConsoleWriter? consoleWriter = null,
        IEventLogFormatter? eventLogFormatter = null,
        IDashboardPresenter? dashboardRenderer = null,
        IReportPresenter? reportRenderer = null)
    {
        ArgumentNullException.ThrowIfNull(reportProvider);

        _options = options ?? PresentationOptions.Default;
        _options.Validate();

        _reportProvider = reportProvider;
        _console = consoleWriter ?? new SerializedConsoleWriter(_options.UseColors);
        _eventLogFormatter = eventLogFormatter ?? new TelemetryEventLogFormatter();
        _dashboardRenderer = dashboardRenderer ?? new ConsoleDashboardRenderer(_console, _options.FrameWidth);
        _reportRenderer = reportRenderer ?? new ConsoleDailyReportRenderer(
            _console,
            _options.FrameWidth,
            _options.IncludeResourceDetailsInReport);

        _eventChannel = Channel.CreateUnbounded<IDomainEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
    }

    /// <inheritdoc />
    public bool TryPresentEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (_disposed || !_options.EnableEventLog)
        {
            return false;
        }

        return _eventChannel.Writer.TryWrite(domainEvent);
    }

    /// <inheritdoc />
    public void RenderDashboard(DailyReport snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _dashboardRenderer.RenderDashboard(snapshot);
    }

    /// <inheritdoc />
    public void RenderFinalReport(DailyReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _reportRenderer.RenderFinalReport(report);
    }

    /// <inheritdoc />
    public void Start(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_lifecycleLock)
        {
            if (_eventLogTask is not null || _dashboardTask is not null)
            {
                return;
            }

            if (_options.EnableEventLog)
            {
                _eventLogTask = ConsumeEventLogAsync(cancellationToken);
            }

            if (_options.EnableLiveDashboard)
            {
                _dashboardCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _dashboardTask = RunDashboardLoopAsync(_dashboardCts.Token);
            }
        }
    }

    /// <inheritdoc />
    public async Task CompleteAndDrainAsync(CancellationToken cancellationToken = default)
    {
        _eventChannel.Writer.TryComplete();

        CancellationTokenSource? dashboardCts;
        Task? eventLogTask;
        Task? dashboardTask;

        lock (_lifecycleLock)
        {
            dashboardCts = _dashboardCts;
            eventLogTask = _eventLogTask;
            dashboardTask = _dashboardTask;
        }

        if (dashboardCts is not null)
        {
            await dashboardCts.CancelAsync().ConfigureAwait(false);
        }

        if (eventLogTask is not null)
        {
            await eventLogTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (dashboardTask is not null)
        {
            await dashboardTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        DrainRemainingEventsSync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _eventChannel.Writer.TryComplete();

        CancellationTokenSource? dashboardCts;
        lock (_lifecycleLock)
        {
            dashboardCts = _dashboardCts;
            _dashboardCts = null;
        }

        dashboardCts?.Cancel();
        dashboardCts?.Dispose();
    }

    private async Task ConsumeEventLogAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var domainEvent in _eventChannel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                var segments = _eventLogFormatter.Format(domainEvent);
                _console.WriteLine(segments);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Eventuali eventi già accodati vengono comunque drenati in CompleteAndDrainAsync.
        }
    }

    private async Task RunDashboardLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.DashboardInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                var snapshot = _reportProvider.GetReport();
                _dashboardRenderer.RenderDashboard(snapshot);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Arresto ordinato della dashboard periodica.
        }
    }

    private void DrainRemainingEventsSync()
    {
        if (!_options.EnableEventLog)
        {
            return;
        }

        while (_eventChannel.Reader.TryRead(out var pendingEvent))
        {
            var segments = _eventLogFormatter.Format(pendingEvent);
            _console.WriteLine(segments);
        }
    }
}

