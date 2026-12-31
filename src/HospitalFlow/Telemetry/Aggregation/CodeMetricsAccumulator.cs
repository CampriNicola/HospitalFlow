using System;
using System.Collections.Generic;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Telemetry.Aggregation;

/// <summary>
/// Accumula volumi, promozioni da aging e campioni temporali suddivisi per <see cref="TriageCode"/>.
/// </summary>
internal sealed class CodeMetricsAccumulator
{
    private static readonly TriageCode[] AllCodes = Enum.GetValues<TriageCode>();

    private readonly Dictionary<TriageCode, CodeBucket> _buckets = [];
    private readonly IReadOnlyDictionary<TriageCode, TimeSpan>? _criticalWaitThresholds;

    public int TotalPromotions { get; private set; }
    public int CriticalWaitThresholdExceedances { get; private set; }

    public CodeMetricsAccumulator(IReadOnlyDictionary<TriageCode, TimeSpan>? criticalWaitThresholds = null)
    {
        _criticalWaitThresholds = criticalWaitThresholds;

        foreach (var code in AllCodes)
        {
            _buckets[code] = new CodeBucket();
        }
    }

    public void RecordArrived(TriageCode initialCode) =>
        _buckets[initialCode].ArrivedCount++;

    public void RecordDiverted(TriageCode initialCode) =>
        _buckets[initialCode].DivertedCount++;

    public void RecordPromoted(TriageCode fromCode, TriageCode toCode)
    {
        _buckets[fromCode].PromotionsOutCount++;
        _buckets[toCode].PromotionsInCount++;
        TotalPromotions++;
    }

    public void RecordQueueWait(TriageCode effectiveCode, TimeSpan queueWaitDuration)
    {
        var sanitized = SanitizeDuration(queueWaitDuration);
        _buckets[effectiveCode].QueueWaitSamples.Add(sanitized);

        if (_criticalWaitThresholds is not null &&
            _criticalWaitThresholds.TryGetValue(effectiveCode, out var threshold) &&
            threshold > TimeSpan.Zero &&
            sanitized > threshold)
        {
            CriticalWaitThresholdExceedances++;
        }
    }

    public void RecordDischarged(TriageCode initialCode, TriageCode finalCode, TimeSpan totalStayDuration)
    {
        var sanitized = SanitizeDuration(totalStayDuration);
        _buckets[initialCode].DischargedByInitialCodeCount++;
        _buckets[finalCode].DischargedByFinalCodeCount++;
        _buckets[initialCode].TotalStaySamples.Add(sanitized);
    }

    public IReadOnlyDictionary<TriageCode, TriageCodeMetrics> BuildSnapshot()
    {
        var result = new Dictionary<TriageCode, TriageCodeMetrics>(AllCodes.Length);

        foreach (var code in AllCodes)
        {
            var bucket = _buckets[code];
            result[code] = new TriageCodeMetrics(
                Code: code,
                ArrivedCount: bucket.ArrivedCount,
                DivertedCount: bucket.DivertedCount,
                DischargedByInitialCodeCount: bucket.DischargedByInitialCodeCount,
                DischargedByFinalCodeCount: bucket.DischargedByFinalCodeCount,
                PromotionsOutCount: bucket.PromotionsOutCount,
                PromotionsInCount: bucket.PromotionsInCount,
                QueueWaitTime: ComputeStatistics(bucket.QueueWaitSamples),
                TotalStayTime: ComputeStatistics(bucket.TotalStaySamples));
        }

        return result;
    }

    private static TimeSpan SanitizeDuration(TimeSpan duration) =>
        duration < TimeSpan.Zero ? TimeSpan.Zero : duration;

    private static WaitTimeStatistics ComputeStatistics(List<TimeSpan> samples)
    {
        if (samples.Count == 0)
        {
            return WaitTimeStatistics.Empty;
        }

        var ticks = new long[samples.Count];
        long sumTicks = 0;

        for (var i = 0; i < samples.Count; i++)
        {
            var current = samples[i].Ticks;
            ticks[i] = current;
            sumTicks += current;
        }

        Array.Sort(ticks);

        var min = TimeSpan.FromTicks(ticks[0]);
        var max = TimeSpan.FromTicks(ticks[^1]);
        var meanTicks = (long)Math.Round(sumTicks / (double)ticks.Length, MidpointRounding.AwayFromZero);
        var mean = TimeSpan.FromTicks(Math.Clamp(meanTicks, ticks[0], ticks[^1]));

        var p95Index = (int)Math.Ceiling(0.95 * ticks.Length) - 1;
        p95Index = Math.Clamp(p95Index, 0, ticks.Length - 1);
        var p95 = TimeSpan.FromTicks(ticks[p95Index]);

        return new WaitTimeStatistics(
            SampleCount: ticks.Length,
            Min: min,
            Mean: mean,
            Max: max,
            P95: p95);
    }

    private sealed class CodeBucket
    {
        public int ArrivedCount { get; set; }
        public int DivertedCount { get; set; }
        public int DischargedByInitialCodeCount { get; set; }
        public int DischargedByFinalCodeCount { get; set; }
        public int PromotionsOutCount { get; set; }
        public int PromotionsInCount { get; set; }
        public List<TimeSpan> QueueWaitSamples { get; } = [];
        public List<TimeSpan> TotalStaySamples { get; } = [];
    }
}

