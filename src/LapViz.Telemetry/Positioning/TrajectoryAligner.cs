using System;
using System.Collections.Generic;
using System.Linq;
using LapViz.Telemetry.Domain;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// Finds the GPS error of a session from its trajectory alone: the shift toward the east and the north that puts it on
/// the reference trajectory of its circuit.
/// </summary>
/// <remarks>
/// <para>
/// The GPS of a session is a few metres off, by a different amount every session, even between two identical lap
/// timers on the same day. A lap time does not see it (a lap crosses the same line twice), but a sector time does (it
/// goes from one line to another, oriented otherwise), and so does any comparison of two sessions on a map.
/// </para>
/// <para>
/// The method: the positions in motion are taken evenly over the session; a coarse search over a grid of shifts (one
/// metre apart, up to <see cref="AlignmentOptions.MaxShift"/>) finds where they best follow the reference; then the
/// shift is refined by least squares on the distance of each position across the reference (point to line), the
/// furthest positions weighing less (Huber weights). A position is only matched with a part of the reference going its way, so that a
/// straight next to another one driven the other way is not taken for it. The corners fix the shift along the track:
/// a reference without them (a straight line) cannot be aligned on and is a <see cref="AlignmentStatus.PoorMatch"/>.
/// </para>
/// <para>
/// With <see cref="AlignmentOptions.EstimateDrift"/>, the shift is also found over windows of time along the session,
/// for a GPS whose error moves (a phone): the correction then follows it (<see cref="PositionCorrection.Drift"/>).
/// </para>
/// </remarks>
public static class TrajectoryAligner
{
    /// <summary>Positions used by the coarse search: a subset, the refinement uses them all.</summary>
    private const int CoarsePositions = 400;

    private const int MaxIterations = 30;

    /// <summary>The scale of the Huber weights, in medians of the distances across the reference.</summary>
    private const double HuberFactor = 1.5;

    /// <summary>The smallest scale of the Huber weights, in metres: under it the distances are GPS noise.</summary>
    private const double MinHuberScale = 0.3;

    /// <summary>The refinement stops once a step moves the shift less than this, in metres.</summary>
    private const double Convergence = 0.002;

    /// <summary>
    /// The weakest direction of the normals (smallest eigenvalue of their matrix, per matched position) must be at least
    /// this, otherwise the shift is not fixed in that direction: the matched part of the reference is (nearly) straight.
    /// Two hairpins on 625 m of straights give 0.02; a straight line gives 0.
    /// </summary>
    private const double MinConditioning = 0.005;

    /// <summary>Aligns the positions of a session on a reference.</summary>
    /// <param name="reference">The reference trajectory of the circuit.</param>
    /// <param name="positions">The positions of the session, in the order of time.</param>
    /// <param name="antenna">Where the antenna is on the vehicle, removed first; null when it is on the reference point.</param>
    /// <param name="options">The limits; null for the defaults.</param>
    public static AlignmentResult Align(ReferenceTrajectory reference, IReadOnlyList<GeoTelemetryData> positions, AntennaOffset? antenna = null, AlignmentOptions? options = null)
    {
        if (reference == null)
            throw new ArgumentNullException(nameof(reference));

        if (positions == null)
            throw new ArgumentNullException(nameof(positions));

        antenna ??= AntennaOffset.None;
        options ??= new AlignmentOptions();
        var minCos = Math.Cos(options.MaxHeadingDifference * Math.PI / 180);

        var moving = Moving(reference.Frame, positions, antenna, options);
        if (moving.Count < options.MinMatchedPositions)
            return new AlignmentResult(AlignmentStatus.NotEnoughData, 0, 0, 0, 0, 0, antenna, Array.Empty<DriftPoint>());

        var (shift, conditioned) = Refine(reference, moving, Coarse(reference, moving, options, minCos), options, minCos);
        var drift = conditioned && options.EstimateDrift ? Drift(reference, moving, shift, options, minCos) : new List<DriftPoint>();
        var constant = new PositionCorrection(shift.X, shift.Y, antenna);
        var final = Matches(reference, moving, fix => Shift(constant, fix), options.MatchRadius, minCos);
        if (drift.Count > 0)
        {
            // A drift that does not lower the residual clearly only follows the line driven in each window
            var drifting = new PositionCorrection(shift.X, shift.Y, antenna, drift);
            var withDrift = Matches(reference, moving, fix => Shift(drifting, fix), options.MatchRadius, minCos);
            if (withDrift.Count >= options.MinMatchedPositions && Rms(withDrift) <= Rms(final) * (1 - options.MinDriftGain))
            {
                final = withDrift;
            }
            else
            {
                drift = new List<DriftPoint>();
            }
        }

        var share = (double)final.Count / moving.Count;
        var residual = Rms(final);
        AlignmentStatus status;
        if (final.Count < options.MinMatchedPositions)
            status = AlignmentStatus.NotEnoughData;
        else if (!conditioned || share < options.MinMatchedShare || residual > options.MaxResidual)
            status = AlignmentStatus.PoorMatch;
        else if (shift.Length > options.MaxShift || drift.Any(p => Math.Sqrt((p.East * p.East) + (p.North * p.North)) > options.MaxShift))
            status = AlignmentStatus.TooFar;
        else
            status = AlignmentStatus.Ok;

        return new AlignmentResult(status, shift.X, shift.Y, residual, final.Count, share, antenna, drift);
    }

    /// <summary>
    /// The shift refined from <paramref name="start"/> by point to line least squares, and whether the positions fix it
    /// in every direction (false: too few positions near the reference, or the matched part of it is nearly straight).
    /// </summary>
    private static (Planar Shift, bool Conditioned) Refine(ReferenceTrajectory reference, List<Fix> fixes, Planar start, AlignmentOptions options, double minCos)
    {
        var shift = start;
        for (var iteration = 0; iteration < MaxIterations; iteration++)
        {
            var current = shift;
            var matches = Matches(reference, fixes, _ => current, options.MatchRadius, minCos);
            if (matches.Count < options.MinMatchedPositions)
                return (shift, false);

            // Point to line least squares, sum of w (n . (p + t + dt - q))^2 minimal, with Huber weights: the positions
            // far from the reference (kerbs, another line) weigh less but still count, since the corners where the
            // reference is least exact are also the ones that fix the shift along the track
            var scale = Math.Max(MinHuberScale, HuberFactor * Median(matches.Select(m => Math.Abs(m.Across))));
            double axx = 0, axy = 0, ayy = 0, bx = 0, by = 0, weights = 0;
            foreach (var m in matches)
            {
                var n = m.Normal;
                var w = Math.Abs(m.Across) <= scale ? 1 : scale / Math.Abs(m.Across);
                weights += w;
                axx += w * n.X * n.X;
                axy += w * n.X * n.Y;
                ayy += w * n.Y * n.Y;
                bx -= w * n.X * m.Across;
                by -= w * n.Y * m.Across;
            }

            // The smallest eigenvalue of the normal matrix: how well the normals fix the weakest direction
            var trace = axx + ayy;
            var det = (axx * ayy) - (axy * axy);
            var smallest = (trace / 2) - Math.Sqrt(Math.Max(0, (trace * trace / 4) - det));
            if (smallest < MinConditioning * weights)
                return (shift, false);

            var step = new Planar(((ayy * bx) - (axy * by)) / det, ((axx * by) - (axy * bx)) / det);
            shift += step;
            if (step.Length < Convergence)
                break;
        }

        return (shift, true);
    }

    /// <summary>
    /// The shift over windows of <see cref="AlignmentOptions.DriftWindowSeconds"/>, every
    /// <see cref="AlignmentOptions.DriftStepSeconds"/>, each refined from the shift of the whole session. A window
    /// that does not fix its shift (too few positions, nearly straight) or moves it further than
    /// <see cref="AlignmentOptions.MaxShift"/> from the whole session gives no point. Empty when the session is shorter
    /// than two windows or the points stay within <see cref="AlignmentOptions.MinDrift"/> of the whole session: a
    /// constant shift is then simpler and as good. The caller also drops it when it does not lower the residual by
    /// <see cref="AlignmentOptions.MinDriftGain"/>.
    /// </summary>
    private static List<DriftPoint> Drift(ReferenceTrajectory reference, List<Fix> moving, Planar global, AlignmentOptions options, double minCos)
    {
        var points = new List<DriftPoint>();
        var first = moving[0].Time;
        var duration = (moving[moving.Count - 1].Time - first).TotalSeconds;
        var half = options.DriftWindowSeconds / 2;
        if (options.DriftWindowSeconds <= 0 || options.DriftStepSeconds <= 0 || duration < 2 * options.DriftWindowSeconds)
            return points;

        for (var centre = half; centre <= duration - half + 1e-9; centre += options.DriftStepSeconds)
        {
            var window = moving.Where(f => Math.Abs((f.Time - first).TotalSeconds - centre) <= half).ToList();
            if (window.Count < options.MinMatchedPositions)
                continue;

            var (shift, conditioned) = Refine(reference, window, global, options, minCos);
            if (conditioned && (shift - global).Length <= options.MaxShift)
                points.Add(new DriftPoint(first.AddSeconds(centre), shift.X, shift.Y));
        }

        if (points.Count < 2 || points.All(p => (new Planar(p.East, p.North) - global).Length < options.MinDrift))
            points.Clear();

        return points;
    }

    private static Planar Shift(PositionCorrection correction, Fix fix)
    {
        var (east, north) = correction.ShiftAt(fix.Time);
        return new Planar(east, north);
    }

    /// <summary>The positions in motion, antenna removed, with their heading, taken evenly up to <see cref="AlignmentOptions.MaxPositions"/>.</summary>
    private static List<Fix> Moving(LocalFrame frame, IReadOnlyList<GeoTelemetryData> positions, AntennaOffset antenna, AlignmentOptions options)
    {
        var valid = positions.Where(p => p != null && !(p.Latitude == 0 && p.Longitude == 0) && !double.IsNaN(p.Latitude) && !double.IsNaN(p.Longitude)).ToList();
        var (points, seconds) = PositionCorrection.ToPlane(frame, valid);
        var vehicle = PositionCorrection.RemoveAntenna(points, seconds, antenna);
        var headings = Kinematics.Headings(vehicle, seconds);

        var fixes = new List<Fix>();
        for (var i = 1; i < vehicle.Length - 1; i++)
        {
            if (Kinematics.Speed(vehicle, seconds, i) >= options.MinSpeed)
                fixes.Add(new Fix(vehicle[i], headings[i], valid[i].Timestamp));
        }

        if (fixes.Count <= options.MaxPositions || options.MaxPositions <= 0)
            return fixes;

        return Enumerable.Range(0, options.MaxPositions).Select(k => fixes[(int)((long)k * fixes.Count / options.MaxPositions)]).ToList();
    }

    /// <summary>
    /// The shift of a grid (one metre apart, within <see cref="AlignmentOptions.MaxShift"/>) where a subset of the
    /// positions best follows the reference: the least sum of squared distances, each capped at the match radius so
    /// that the positions elsewhere (pit lane, another straight) weigh the same whatever their distance.
    /// </summary>
    private static Planar Coarse(ReferenceTrajectory reference, List<Fix> moving, AlignmentOptions options, double minCos)
    {
        var subset = moving.Count <= CoarsePositions
            ? moving
            : Enumerable.Range(0, CoarsePositions).Select(k => moving[k * moving.Count / CoarsePositions]).ToList();
        var radius = options.MatchRadius;
        var cap = radius * radius;
        var range = (int)Math.Ceiling(options.MaxShift);
        var best = default(Planar);
        var bestCost = double.MaxValue;
        for (var dx = -range; dx <= range; dx++)
        {
            for (var dy = -range; dy <= range; dy++)
            {
                if ((dx * dx) + (dy * dy) > range * range)
                    continue;

                var shift = new Planar(dx, dy);
                var cost = 0.0;
                foreach (var fix in subset)
                {
                    var match = reference.Nearest(fix.Point + shift, fix.Heading, radius, minCos);
                    cost += match is { } m ? m.Distance * m.Distance : cap;
                    if (cost >= bestCost)
                        break;
                }

                // Equal costs: the smaller shift, the grid being walked from a corner
                if (cost < bestCost || (cost == bestCost && shift.Length < best.Length))
                {
                    bestCost = cost;
                    best = shift;
                }
            }
        }

        return best;
    }

    private static double Rms(List<Matched> matches) => matches.Count == 0 ? 0 : Math.Sqrt(matches.Average(m => m.Across * m.Across));

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0)
            return 0;

        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    private static List<Matched> Matches(ReferenceTrajectory reference, List<Fix> moving, Func<Fix, Planar> shift, double radius, double minCos)
    {
        var result = new List<Matched>(moving.Count);
        foreach (var fix in moving)
        {
            var p = fix.Point + shift(fix);
            if (reference.Nearest(p, fix.Heading, radius, minCos) is { } match)
                result.Add(new Matched(match.Normal, Planar.Dot(match.Normal, p - match.Point)));
        }

        return result;
    }

    /// <summary>A position in motion on the plane of the reference, antenna removed, its heading and its time.</summary>
    private readonly struct Fix
    {
        public Fix(Planar point, Planar heading, DateTimeOffset time)
        {
            Point = point;
            Heading = heading;
            Time = time;
        }

        public Planar Point { get; }

        public Planar Heading { get; }

        public DateTimeOffset Time { get; }
    }

    /// <summary>A matched position: the normal of the reference there and its signed distance across it.</summary>
    private readonly struct Matched
    {
        public Matched(Planar normal, double across)
        {
            Normal = normal;
            Across = across;
        }

        public Planar Normal { get; }

        public double Across { get; }
    }
}
