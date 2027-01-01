using System;
using System.Globalization;
using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Formatting;

/// <summary>
/// Funzioni pure di formattazione numerica e temporale per mantenere un aspetto uniforme
/// tra log, dashboard e report finale.
/// </summary>
internal static class FormattingHelpers
{
    private static readonly CultureInfo ItalianCulture = CultureInfo.GetCultureInfo("it-IT");

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToLocalTime().ToString("HH:mm:ss", ItalianCulture);

    public static string FormatDateTime(DateTimeOffset? timestamp) =>
        timestamp.HasValue
            ? timestamp.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss", ItalianCulture)
            : "n/d";

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        if (duration.TotalHours >= 1)
        {
            return $"{(int)duration.TotalHours}h {duration.Minutes:00}m {duration.Seconds:00}s";
        }

        if (duration.TotalMinutes >= 1)
        {
            return $"{duration.Minutes}m {duration.Seconds:00}s";
        }

        return duration.TotalSeconds.ToString("0.0", ItalianCulture) + "s";
    }

    public static string FormatWaitTimeOrDash(WaitTimeStatistics stats, Func<WaitTimeStatistics, TimeSpan> selector) =>
        stats.SampleCount > 0 ? FormatDuration(selector(stats)) : "-";

    public static string FormatPercent(double ratio)
    {
        var clamped = double.IsFinite(ratio) ? Math.Clamp(ratio, 0.0, 1.0) : 0.0;
        return (clamped * 100.0).ToString("0.0", ItalianCulture) + "%";
    }

    public static string BuildBar(double ratio, int width = 16)
    {
        var clamped = double.IsFinite(ratio) ? Math.Clamp(ratio, 0.0, 1.0) : 0.0;
        var filled = (int)Math.Round(clamped * width, MidpointRounding.AwayFromZero);
        filled = Math.Clamp(filled, 0, width);
        return "[" + new string('#', filled) + new string('-', width - filled) + "]";
    }

    public static string HorizontalRule(int width, char ch = '─') => new(ch, width);

    public static string CenteredBanner(string title, int width)
    {
        var trimmed = title.Trim();
        if (trimmed.Length >= width - 4)
        {
            return trimmed;
        }

        var remaining = width - trimmed.Length;
        var left = remaining / 2;
        var right = remaining - left;
        return new string(' ', left) + trimmed + new string(' ', right);
    }
}

