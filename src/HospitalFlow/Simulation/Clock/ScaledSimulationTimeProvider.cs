using System;
using System.Threading;

namespace HospitalFlow.Simulation.Clock;

/// <summary>
/// <see cref="TimeProvider"/> che accelera l'orologio simulato (<see cref="GetUtcNow"/>)
/// secondo il fattore <c>timeScale</c>, mantenendo monotonia stretta tra thread concorrenti.
/// I timer creati tramite <see cref="CreateTimer"/> sono delegati direttamente al clock sottostante
/// così da evitare doppia scalatura quando <c>PeriodicTimer</c> o <c>Task.Delay</c> ricevono
/// durate già convertite con <c>TimeConfiguration.ToRealDuration</c>.
/// </summary>
public sealed class ScaledSimulationTimeProvider : TimeProvider
{
    private readonly TimeProvider _realTimeProvider;
    private readonly double _timeScale;
    private readonly long _startTimestamp;
    private readonly long _startSimulatedUtcTicks;
    private long _lastReturnedUtcTicks;

    public ScaledSimulationTimeProvider(
        double timeScale,
        DateTimeOffset? startSimulatedTime = null,
        TimeProvider? realTimeProvider = null)
    {
        if (double.IsNaN(timeScale) || double.IsInfinity(timeScale) || timeScale <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeScale),
                timeScale,
                "La scala temporale deve essere un numero finito strettamente positivo.");
        }

        _realTimeProvider = realTimeProvider ?? System;
        _timeScale = timeScale;
        _startTimestamp = _realTimeProvider.GetTimestamp();

        var initialSimulated = (startSimulatedTime ?? _realTimeProvider.GetUtcNow()).ToUniversalTime();
        _startSimulatedUtcTicks = initialSimulated.UtcTicks;
        _lastReturnedUtcTicks = _startSimulatedUtcTicks;
    }

    public double TimeScale => _timeScale;

    public DateTimeOffset StartSimulatedTime => new(_startSimulatedUtcTicks, TimeSpan.Zero);

    public override long TimestampFrequency => _realTimeProvider.TimestampFrequency;

    public override long GetTimestamp() => _realTimeProvider.GetTimestamp();

    public override DateTimeOffset GetUtcNow()
    {
        var realElapsed = _realTimeProvider.GetElapsedTime(_startTimestamp);
        if (realElapsed < TimeSpan.Zero)
        {
            realElapsed = TimeSpan.Zero;
        }

        var scaledTicks = (long)Math.Round(realElapsed.Ticks * _timeScale);
        var candidateTicks = _startSimulatedUtcTicks + scaledTicks;

        // Garantisce monotonia non decrescente anche sotto chiamate concorrenti multi-thread.
        while (true)
        {
            var observed = Volatile.Read(ref _lastReturnedUtcTicks);
            var monotonicTicks = Math.Max(observed, candidateTicks);

            if (monotonicTicks == observed)
            {
                return new DateTimeOffset(observed, TimeSpan.Zero);
            }

            if (Interlocked.CompareExchange(ref _lastReturnedUtcTicks, monotonicTicks, observed) == observed)
            {
                return new DateTimeOffset(monotonicTicks, TimeSpan.Zero);
            }
        }
    }

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period) =>
        _realTimeProvider.CreateTimer(callback, state, dueTime, period);
}

