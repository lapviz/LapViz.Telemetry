using System;
using System.Globalization;
#if !NETSTANDARD2_0
using System.Linq;
#endif

namespace LapViz.Telemetry.Utils;

/// <summary>
/// Formatting and parsing helpers for displaying and interpreting TimeSpan timing values.
/// All formatting logic lives here — models carry raw TimeSpan values.
/// </summary>
public static class TimingFormatters
{
    /// <summary>More than any timing value (about 3 000 years), and far from the limit of a TimeSpan.</summary>
    private const decimal MaxSeconds = 100_000_000_000m;

    /// <summary>
    /// Formats a lap or sector time for display, rounded to the millisecond.
    /// Examples: "48.749", "1:23.456", null → ""
    /// </summary>
    public static string FormatLapTime(TimeSpan? time)
    {
        if (!time.HasValue) return "";

        if (time.Value < TimeSpan.Zero) return "";

        // Round to milliseconds before splitting, else 119.9996 s would give "1:60.000"
        var totalMs = (long)Math.Round(time.Value.TotalMilliseconds, MidpointRounding.AwayFromZero);

        if (totalMs < 60_000)
            return string.Format(CultureInfo.InvariantCulture, "{0:0.000}", totalMs / 1000.0);

        return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00.000}", totalMs / 60_000, (totalMs % 60_000) / 1000.0);
    }

    /// <summary>
    /// Formats a lap or sector time for display, optionally with a sign prefix.
    /// Examples: "+48.749", "-1:23.456", null → defaultValue
    /// </summary>
    public static string FormatLapTime(TimeSpan? time, string defaultValue, bool addSign = false)
    {
        if (!time.HasValue) return defaultValue;

        var formatted = FormatLapTime(time);
        if (string.IsNullOrEmpty(formatted)) return defaultValue;

        if (addSign)
        {
            if (time.Value < TimeSpan.Zero)
                formatted = "-" + formatted;
            else if (time.Value > TimeSpan.Zero)
                formatted = "+" + formatted;
        }

        return formatted;
    }

    /// <summary>
    /// Formats a gap or an interval as OpenLiveTiming shows it, rounded to the millisecond.
    /// Examples: "+12.345", "+1:23.456", "-0.250".
    /// </summary>
    public static string FormatGap(TimeSpan gap)
    {
        // Round to milliseconds before splitting, else 119.9996 s would give "+1:60.000"
        var totalMs = (long)Math.Round(gap.TotalMilliseconds, MidpointRounding.AwayFromZero);
        var sign = totalMs < 0 ? "-" : "+";
        totalMs = Math.Abs(totalMs);

        if (totalMs < 60_000)
            return string.Format(CultureInfo.InvariantCulture, "{0}{1:F3}", sign, totalMs / 1000.0);

        return string.Format(CultureInfo.InvariantCulture, "{0}{1}:{2:00.000}", sign, totalMs / 60_000, (totalMs % 60_000) / 1000.0);
    }

    /// <summary>
    /// Formats a gap in laps as OpenLiveTiming shows it. Examples: "+1 Lap", "+3 Laps".
    /// </summary>
    public static string FormatLapsGap(int laps) =>
        laps == 1 ? "+1 Lap" : string.Format(CultureInfo.InvariantCulture, "+{0} Laps", laps);

    /// <summary>
    /// Formats a session elapsed time or countdown for display.
    /// Examples: "12:34", "1:23:45", null → ""
    /// </summary>
    public static string FormatSessionTime(TimeSpan? time)
    {
        if (!time.HasValue) return "";

        return time.Value.TotalHours >= 1
            ? time.Value.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : time.Value.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats an array of sector times for display, returning "-" for null entries.
    /// </summary>
    public static string FormatSectorTime(TimeSpan?[] sectorTimes, int sectorIndex)
    {
        if (sectorTimes == null || sectorTimes.Length <= sectorIndex || !sectorTimes[sectorIndex].HasValue)
            return "-";

        return FormatLapTime(sectorTimes[sectorIndex]);
    }

    /// <summary>
    /// Parses a timing string (e.g. "48.749", "1:23.456") into a TimeSpan.
    /// Handles both comma and dot decimal separators. Exact to the tick: "1:01.001" is 61 001 ms, so that a time
    /// formatted then parsed is equal to the original.
    /// </summary>
    public static TimeSpan? ParseLapTime(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return null;

        // Sentinel values from timing sources that indicate no valid time
        if (timeStr.Equals("-", StringComparison.Ordinal) ||
            StringEqualsIgnoreCase(timeStr, "No Time") ||
            StringEqualsIgnoreCase(timeStr, "N/A") ||
            StringEqualsIgnoreCase(timeStr, "DNS") ||
            StringEqualsIgnoreCase(timeStr, "DNF") ||
            StringEqualsIgnoreCase(timeStr, "DSQ") ||
            StringEqualsIgnoreCase(timeStr, "PIT"))
            return null;

        var normalized = timeStr.Replace(',', '.');
        var parts = normalized.Split(':');

        if (parts.Length == 3)
        {
            if (int.TryParse(parts[0], out var hours) &&
                int.TryParse(parts[1], out var mins) &&
                TryParseSeconds(parts[2], out var secs))
            {
                return TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(mins) + secs;
            }
        }

        if (parts.Length == 2)
        {
            if (int.TryParse(parts[0], out var mins) &&
                TryParseSeconds(parts[1], out var secs))
            {
                return TimeSpan.FromMinutes(mins) + secs;
            }
        }

        if (TryParseSeconds(normalized, out var totalSecs))
        {
            return totalSecs;
        }

        return null;
    }

    /// <summary>
    /// Parses a millisecond string (e.g. "48749") into a TimeSpan.
    /// </summary>
    public static TimeSpan? ParseMilliseconds(string msString)
    {
        if (string.IsNullOrEmpty(msString)) return null;
        if (!long.TryParse(msString, out var ms)) return null;
        return TimeSpan.FromMilliseconds(ms);
    }

    /// <summary>
    /// Parses a time-of-day string (e.g. "14:23:45", "9:05") into a DateTimeOffset
    /// using today's date and the local offset.
    /// </summary>
    public static DateTimeOffset? ParseTimeOfDay(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return null;

        string[] formats = { "H:mm:ss", "HH:mm:ss", "H:mm", "HH:mm" };
        if (TimeSpan.TryParseExact(timeStr.Trim(), formats, CultureInfo.InvariantCulture, out var tod))
        {
            var now = DateTimeOffset.Now;
            return new DateTimeOffset(now.Date + tod, now.Offset);
        }

        return null;
    }

    /// <summary>
    /// Formats a DateTimeOffset as a time-of-day string ("HH:mm:ss").
    /// </summary>
    public static string FormatTimeOfDay(DateTimeOffset? time)
    {
        if (!time.HasValue) return "";
        return time.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Parses a track length string (e.g. "1.594 km", "3.450", "1594 m") into kilometers.
    /// </summary>
    public static double ParseTrackLength(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;

        var normalized = value.Trim()
            .Replace(",", ".");

        // Strip known unit suffixes
        bool hasKm = normalized.IndexOf("km", StringComparison.OrdinalIgnoreCase) >= 0;
        bool hasMi = normalized.IndexOf("mi", StringComparison.OrdinalIgnoreCase) >= 0;

        normalized = StringReplaceIgnoreCase(normalized, "km", "");
        normalized = StringReplaceIgnoreCase(normalized, "mi", "");
        normalized = normalized.Trim();

        // Detect meters: has 'm' but not 'km'/'mi'
        bool isMeters = !hasKm && !hasMi
            && value.IndexOf("m", StringComparison.OrdinalIgnoreCase) >= 0;

        if (isMeters)
            normalized = StringReplaceIgnoreCase(normalized, "m", "").Trim();

        if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
        {
            return isMeters ? result / 1000.0 : result;
        }

        return 0;
    }

    /// <summary>
    /// Parses a session time string (e.g. "12:34", "1:23:45") into a TimeSpan.
    /// Also handles plain seconds and minute:seconds.milliseconds formats.
    /// </summary>
    public static TimeSpan? ParseSessionTime(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return null;

        var normalized = timeStr.Trim().Replace(',', '.');
        var parts = normalized.Split(':');

        if (parts.Length == 3)
        {
            if (int.TryParse(parts[0], out var hours) &&
                int.TryParse(parts[1], out var mins) &&
                TryParseSeconds(parts[2], out var secs))
            {
                return TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(mins) + secs;
            }
        }

        if (parts.Length == 2)
        {
            if (int.TryParse(parts[0], out var mins) &&
                TryParseSeconds(parts[1], out var secs))
            {
                return TimeSpan.FromMinutes(mins) + secs;
            }
        }

        if (TryParseSeconds(normalized, out var totalSecs))
        {
            return totalSecs;
        }

        return null;
    }

    /// <summary>
    /// Formats a track length in km for display (e.g. 1.594 → "1.594 km").
    /// Returns empty string if the value is 0.
    /// </summary>
    public static string FormatTrackLength(double km)
    {
        if (km <= 0) return "";
        return string.Format(CultureInfo.InvariantCulture, "{0:0.000} km", km);
    }

    /// <summary>
    /// Parses seconds as a decimal number: a double cannot hold most milliseconds exactly, and
    /// <see cref="TimeSpan.FromSeconds(double)"/> then loses a tick. False for a number no TimeSpan can hold.
    /// </summary>
    private static bool TryParseSeconds(string value, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (!decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var seconds) ||
            Math.Abs(seconds) > MaxSeconds)
            return false;

        time = TimeSpan.FromTicks((long)Math.Round(seconds * TimeSpan.TicksPerSecond, MidpointRounding.AwayFromZero));
        return true;
    }

    private static bool StringEqualsIgnoreCase(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string StringReplaceIgnoreCase(string source, string oldValue, string newValue)
    {
#if NETSTANDARD2_0
        // netstandard2.0 doesn't have string.Replace with StringComparison overload
        int index;
        while ((index = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            source = source.Substring(0, index) + newValue + source.Substring(index + oldValue.Length);
        }

        return source;
#else
        return source.Replace(oldValue, newValue, StringComparison.OrdinalIgnoreCase);
#endif
    }
}
