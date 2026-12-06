using System;
using System.Collections.Generic;

namespace LapViz.Telemetry.Positioning;

/// <summary>Headings and speeds taken from the positions alone, whatever the logger wrote as its own speed.</summary>
internal static class Kinematics
{
    /// <summary>Two fixes further apart in time do not give a heading: the vehicle may have done anything in between.</summary>
    public const double MaxGapSeconds = 2;

    /// <summary>Under this displacement between the neighbours of a fix, its heading is the previous one (standing still).</summary>
    private const double MinDisplacement = 0.3;

    /// <summary>
    /// The heading of every fix (a unit vector), from its two neighbours. A fix standing still, or next to a gap of the
    /// recording, takes the heading of the fix before it (or after it, at the start); zero when the vehicle never moves.
    /// </summary>
    public static Planar[] Headings(IReadOnlyList<Planar> points, IReadOnlyList<double> seconds)
    {
        var headings = new Planar[points.Count];
        var known = new bool[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            var before = i > 0 && seconds[i] - seconds[i - 1] <= MaxGapSeconds ? i - 1 : i;
            var after = i < points.Count - 1 && seconds[i + 1] - seconds[i] <= MaxGapSeconds ? i + 1 : i;
            var move = points[after] - points[before];
            if (move.Length >= MinDisplacement)
            {
                headings[i] = move.Unit;
                known[i] = true;
            }
        }

        // Standing still: the last heading known, then the first one for the fixes before it
        var first = Array.IndexOf(known, true);
        if (first < 0)
            return headings;

        for (var i = 0; i < first; i++)
            headings[i] = headings[first];

        for (var i = first + 1; i < points.Count; i++)
        {
            if (!known[i])
                headings[i] = headings[i - 1];
        }

        return headings;
    }

    /// <summary>The speed of a fix in metres per second, from its two neighbours; zero next to a gap of the recording.</summary>
    public static double Speed(IReadOnlyList<Planar> points, IReadOnlyList<double> seconds, int i)
    {
        if (i == 0 || i == points.Count - 1)
            return 0;

        var dt = seconds[i + 1] - seconds[i - 1];
        if (dt <= 0 || dt > 2 * MaxGapSeconds)
            return 0;

        return (points[i + 1] - points[i - 1]).Length / dt;
    }
}
