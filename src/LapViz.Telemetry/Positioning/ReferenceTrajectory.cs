using System;
using System.Collections.Generic;
using System.Linq;
using LapViz.Telemetry.Domain;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// The typical trajectory of a circuit, onto which the sessions are aligned: one or several good laps averaged, or a
/// line surveyed on site (a high precision GNSS receiver). Its frame is the frame of the circuit: a session aligned on
/// it, and every view offset measured against it, stay consistent with each other.
/// </summary>
/// <remarks>
/// The line is resampled every <see cref="Spacing"/> metres and indexed on a grid, so that finding the nearest part of
/// it costs the same whatever the length of the circuit.
/// </remarks>
public sealed class ReferenceTrajectory
{
    /// <summary>Distance between two points of the resampled line, in metres.</summary>
    public const double Spacing = 1;

    /// <summary>Side of a cell of the spatial index, in metres.</summary>
    private const double CellSize = 8;

    /// <summary>Fixes of a lap averaged at most on each side of a point when the line is built from laps (GPS noise).</summary>
    private const int SmoothingHalfWindow = 2;

    /// <summary>
    /// Only the fixes this close along the lap are averaged, in metres: a window of fixes alone would cut the tight
    /// corners of a lap recorded at a low rate (a hairpin of 4 m radius between fixes 2 m apart).
    /// </summary>
    private const double SmoothingRadius = 1.5;

    /// <summary>When laps are averaged, the point of another lap used must be this close to the first lap.</summary>
    private const double AveragingRadius = 10;

    private readonly Planar[] _points;
    private readonly Planar[] _tangents;
    private readonly double[] _arcs;
    private readonly Dictionary<long, List<int>> _cells = new ();

    private ReferenceTrajectory(LocalFrame frame, Planar[] points, bool closed)
    {
        Frame = frame;
        IsClosed = closed;
        _points = points;
        _arcs = new double[points.Length];
        for (var i = 1; i < points.Length; i++)
            _arcs[i] = _arcs[i - 1] + (points[i] - points[i - 1]).Length;

        _tangents = new Planar[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var before = i > 0 ? points[i - 1] : closed ? points[points.Length - 2] : points[i];
            var after = i < points.Length - 1 ? points[i + 1] : closed ? points[1] : points[i];
            _tangents[i] = (after - before).Unit;
        }

        for (var i = 0; i < SegmentCount; i++)
            Index(i);
    }

    /// <summary>Whether the line is a loop (a closed circuit), or goes from a start to a finish (a hill climb, a rally stage).</summary>
    public bool IsClosed { get; }

    /// <summary>The length of the line, in metres.</summary>
    public double Length => _arcs[_arcs.Length - 1];

    /// <summary>The frame of the plane: metres around the first point of the line.</summary>
    internal LocalFrame Frame { get; }

    private int SegmentCount => _points.Length - 1;

    /// <summary>The trajectory of one lap.</summary>
    /// <param name="lap">The positions of the lap, in order.</param>
    /// <param name="closed">A lap of a closed circuit (the default), or a run from a start to a finish.</param>
    public static ReferenceTrajectory FromLap(IEnumerable<GeoCoordinates> lap, bool closed = true) =>
        FromLaps(new[] { lap ?? throw new ArgumentNullException(nameof(lap)) }, closed);

    /// <summary>
    /// The typical trajectory of several laps: the first lap, each of its points moved to the mean of the nearest points
    /// of every lap going the same way. Averaging laps of one session removes the noise of the GPS; the laps should all
    /// come from one session, or from sessions already aligned on each other, since a GPS error common to a session is
    /// not noise.
    /// </summary>
    /// <param name="laps">The positions of each lap, in order.</param>
    /// <param name="closed">Laps of a closed circuit (the default), or runs from a start to a finish.</param>
    public static ReferenceTrajectory FromLaps(IEnumerable<IEnumerable<GeoCoordinates>> laps, bool closed = true)
    {
        if (laps == null)
            throw new ArgumentNullException(nameof(laps));

        var all = laps.Select(lap => (lap ?? Enumerable.Empty<GeoCoordinates>()).Where(Valid).ToList()).Where(lap => lap.Count > 0).ToList();
        if (all.Count == 0 || all[0].Count < 10)
            throw new ArgumentException("A reference needs a lap of at least 10 positions.", nameof(laps));

        var frame = new LocalFrame(all[0][0].Latitude, all[0][0].Longitude);
        var lines = all
            .Where(lap => lap.Count >= 10)
            .Select(lap => new ReferenceTrajectory(frame, Resample(Smooth(Distinct(lap.Select(p => frame.ToPlane(p.Latitude, p.Longitude)).ToList())), closed), closed))
            .ToList();
        if (lines.Count == 1)
            return lines[0];

        var template = lines[0]._points;
        var averaged = new Planar[template.Length];
        for (var i = 0; i < template.Length; i++)
        {
            var sum = template[i];
            var count = 1;
            foreach (var other in lines.Skip(1))
            {
                if (other.Nearest(template[i], lines[0]._tangents[i], AveragingRadius, 0.7) is { } match)
                {
                    sum += match.Point;
                    count++;
                }
            }

            averaged[i] = sum * (1.0 / count);
        }

        return new ReferenceTrajectory(frame, Resample(averaged.ToList(), closed), closed);
    }

    /// <summary>
    /// A line surveyed on site, taken as it is: no smoothing, since a survey has no GPS noise to remove. The line of
    /// the circuit, its centre line or the trajectory of a lap driven with a high precision receiver.
    /// </summary>
    /// <param name="line">The points of the line, in order.</param>
    /// <param name="closed">A loop (the default), or a line from a start to a finish.</param>
    public static ReferenceTrajectory FromLine(IEnumerable<GeoCoordinates> line, bool closed = true)
    {
        if (line == null)
            throw new ArgumentNullException(nameof(line));

        var points = line.Where(Valid).ToList();
        if (points.Count < 3)
            throw new ArgumentException("A line needs at least 3 points.", nameof(line));

        var frame = new LocalFrame(points[0].Latitude, points[0].Longitude);
        return new ReferenceTrajectory(frame, Resample(Distinct(points.Select(p => frame.ToPlane(p.Latitude, p.Longitude)).ToList()), closed), closed);
    }

    /// <summary>The points of the line, every <see cref="Spacing"/> metres (a loop ends on its first point).</summary>
    public IReadOnlyList<GeoCoordinates> ToCoordinates() => _points.Select(p =>
    {
        var (latitude, longitude) = Frame.ToGeo(p);
        return new GeoCoordinates(latitude, longitude);
    }).ToList();

    /// <summary>
    /// The nearest point of the line within <paramref name="radius"/> metres, on a part going the way of
    /// <paramref name="heading"/> (the cosine of the angle at least <paramref name="minCos"/>; any way when the heading is
    /// zero). Null when there is none: the position is elsewhere (pit lane, paddock) or goes another way (the straight
    /// next to it, driven the other way).
    /// </summary>
    internal Match? Nearest(Planar point, Planar heading, double radius, double minCos)
    {
        var anyWay = heading.X == 0 && heading.Y == 0;
        var best = radius;
        Match? found = null;
        var minX = Cell(point.X - radius);
        var maxX = Cell(point.X + radius);
        var minY = Cell(point.Y - radius);
        var maxY = Cell(point.Y + radius);
        for (var cx = minX; cx <= maxX; cx++)
        {
            for (var cy = minY; cy <= maxY; cy++)
            {
                if (!_cells.TryGetValue(Key(cx, cy), out var segments))
                    continue;

                foreach (var i in segments)
                {
                    var a = _points[i];
                    var direction = _points[i + 1] - a;
                    var length2 = Planar.Dot(direction, direction);
                    if (length2 == 0)
                        continue;

                    var tangent = direction * (1 / Math.Sqrt(length2));
                    if (!anyWay && Planar.Dot(tangent, heading) < minCos)
                        continue;

                    var u = Planar.Dot(point - a, direction) / length2;
                    u = u < 0 ? 0 : u > 1 ? 1 : u;
                    var nearest = a + (direction * u);
                    var distance = (point - nearest).Length;
                    if (distance <= best)
                    {
                        best = distance;
                        found = new Match(nearest, tangent, _arcs[i] + (u * Math.Sqrt(length2)), distance);
                    }
                }
            }
        }

        return found;
    }

    private static bool Valid(GeoCoordinates? p) =>
        p != null && !(p.Latitude == 0 && p.Longitude == 0) && !double.IsNaN(p.Latitude) && !double.IsNaN(p.Longitude);

    /// <summary>The points without the repeats of a logger standing still.</summary>
    private static List<Planar> Distinct(List<Planar> points)
    {
        var result = new List<Planar>(points.Count);
        foreach (var p in points)
        {
            if (result.Count == 0 || (p - result[result.Count - 1]).Length >= 0.05)
                result.Add(p);
        }

        return result;
    }

    private static List<Planar> Smooth(List<Planar> points)
    {
        var result = new List<Planar>(points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            // The same number of fixes on both sides, so that a straight stays where it is
            var half = 0;
            var before = 0.0;
            var after = 0.0;
            while (half < SmoothingHalfWindow && i - half - 1 >= 0 && i + half + 1 < points.Count)
            {
                before += (points[i - half] - points[i - half - 1]).Length;
                after += (points[i + half + 1] - points[i + half]).Length;
                if (before > SmoothingRadius || after > SmoothingRadius)
                    break;

                half++;
            }

            var sum = default(Planar);
            for (var j = i - half; j <= i + half; j++)
                sum += points[j];

            result.Add(sum * (1.0 / ((2 * half) + 1)));
        }

        return result;
    }

    /// <summary>The line every <see cref="Spacing"/> metres; a loop is closed on its first point.</summary>
    private static Planar[] Resample(List<Planar> points, bool closed)
    {
        if (closed && points.Count > 1 && (points[points.Count - 1] - points[0]).Length > 0)
            points = points.Concat(new[] { points[0] }).ToList();

        var total = 0.0;
        for (var i = 1; i < points.Count; i++)
            total += (points[i] - points[i - 1]).Length;

        if (total < 10 * Spacing)
            throw new ArgumentException("The reference must be at least 10 m long.");

        var count = Math.Max(2, (int)Math.Round(total / Spacing));
        var step = total / count;
        var result = new Planar[count + 1];
        result[0] = points[0];
        var segment = 1;
        var walked = 0.0;
        var segmentLength = (points[1] - points[0]).Length;
        for (var k = 1; k < count; k++)
        {
            var target = k * step;
            while (walked + segmentLength < target && segment < points.Count - 1)
            {
                walked += segmentLength;
                segment++;
                segmentLength = (points[segment] - points[segment - 1]).Length;
            }

            var u = segmentLength > 0 ? (target - walked) / segmentLength : 0;
            result[k] = points[segment - 1] + ((points[segment] - points[segment - 1]) * u);
        }

        result[count] = points[points.Count - 1];
        return result;
    }

    private static int Cell(double metres) => (int)Math.Floor(metres / CellSize);

    private static long Key(int cx, int cy) => ((long)cx << 32) | (uint)cy;

    private void Index(int segment)
    {
        var a = _points[segment];
        var b = _points[segment + 1];
        for (var cx = Cell(Math.Min(a.X, b.X)); cx <= Cell(Math.Max(a.X, b.X)); cx++)
        {
            for (var cy = Cell(Math.Min(a.Y, b.Y)); cy <= Cell(Math.Max(a.Y, b.Y)); cy++)
            {
                var key = Key(cx, cy);
                if (!_cells.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    _cells[key] = list;
                }

                list.Add(segment);
            }
        }
    }

    /// <summary>The nearest point of the line, the direction of the line there, its distance along the line and from the position.</summary>
    internal readonly struct Match
    {
        public Match(Planar point, Planar tangent, double arc, double distance)
        {
            Point = point;
            Tangent = tangent;
            Arc = arc;
            Distance = distance;
        }

        public Planar Point { get; }

        public Planar Tangent { get; }

        public double Arc { get; }

        public double Distance { get; }

        /// <summary>The direction across the line (to the right of it).</summary>
        public Planar Normal => Tangent.Right;
    }
}
