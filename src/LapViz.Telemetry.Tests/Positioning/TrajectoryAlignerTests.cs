using LapViz.Telemetry.Domain;
using LapViz.Telemetry.Positioning;

namespace LapViz.Telemetry.Tests.Positioning;

/// <summary>
/// The alignment of a session on a reference trajectory, on synthetic circuits: a curve with corners of every
/// direction, and a hairpin whose two straights run 8 m apart, driven both ways. The sessions are the same curve
/// driven at constant speed, with a GPS error added (a shift, noise, an antenna away from the driver).
/// </summary>
public class TrajectoryAlignerTests
{
    private const double Latitude = 45.0;
    private const double Longitude = 3.0;
    private const double MetresPerDegree = 111_320;
    private static readonly DateTimeOffset Start = new (2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Finds_The_Gps_Error_Of_A_Session()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Curvy, laps: 3, hz: 10, east: 2, north: -3));

        Assert.True(result.IsAligned, result.ToString());
        Assert.Equal(-2, result.East, 1);
        Assert.Equal(3, result.North, 1);
        Assert.True(result.Residual < 0.1, result.ToString());
        Assert.True(result.MatchedShare > 0.95, result.ToString());
    }

    [Fact]
    public void Finds_It_Through_The_Noise_Of_A_Phone_At_One_Hertz()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Curvy, laps: 8, hz: 1, east: -1.5, north: 2.5, noise: 0.8, seed: 3));

        Assert.True(result.IsAligned, result.ToString());
        Assert.InRange(result.East, 1.5 - 0.25, 1.5 + 0.25);
        Assert.InRange(result.North, -2.5 - 0.25, -2.5 + 0.25);
    }

    [Fact]
    public void Finds_A_Large_Error()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Curvy, laps: 2, hz: 10, east: 9, north: 8));

        Assert.True(result.IsAligned, result.ToString());
        Assert.Equal(-9, result.East, 1);
        Assert.Equal(-8, result.North, 1);
    }

    [Fact]
    public void Does_Not_Take_The_Straight_Driven_The_Other_Way()
    {
        // The two straights are 8 m apart: shifted 5 m toward the other one, each position is nearer to it
        var reference = ReferenceTrajectory.FromLap(Drive(Hairpin, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Hairpin, laps: 3, hz: 10, north: 5));

        Assert.True(result.IsAligned, result.ToString());
        Assert.Equal(0, result.East, 1);
        Assert.Equal(-5, result.North, 1);
    }

    [Fact]
    public void Leaves_Out_The_Pit_Lane()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));
        var session = Drive(Curvy, laps: 4, hz: 10, east: 1, north: 1).ToList();

        // A pit lane away from the track, driven at 15 m/s for a fifth of the session
        var end = session[^1].Timestamp;
        var pit = Enumerable.Range(0, session.Count / 4).Select(i => Fix(-300 + (i * 1.5), -400, end.AddSeconds((i + 1) * 0.1), east: 1, north: 1)).ToList();
        session.AddRange(pit);

        var result = TrajectoryAligner.Align(reference, session);

        Assert.True(result.IsAligned, result.ToString());
        Assert.Equal(-1, result.East, 1);
        Assert.Equal(-1, result.North, 1);
        Assert.InRange(result.MatchedShare, 0.75, 0.85);
    }

    [Fact]
    public void Refuses_Another_Circuit()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Hairpin, laps: 3, hz: 10));

        Assert.False(result.IsAligned);
        Assert.Null(result.Correction);
    }

    [Fact]
    public void Refuses_A_Session_Standing_Still()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));
        var standing = Enumerable.Range(0, 600).Select(i => Fix(80, 0, Start.AddSeconds(i * 0.1))).ToList();

        Assert.Equal(AlignmentStatus.NotEnoughData, TrajectoryAligner.Align(reference, standing).Status);
        Assert.Equal(AlignmentStatus.NotEnoughData, TrajectoryAligner.Align(reference, new List<GeoTelemetryData>()).Status);
    }

    [Fact]
    public void Cannot_Align_On_A_Straight_Line()
    {
        // Along a straight, a shift along it changes nothing: the error cannot be found
        var line = ReferenceTrajectory.FromLine(Enumerable.Range(0, 51).Select(i => Geo(i * 10.0, 0)), closed: false);
        var session = Enumerable.Range(0, 400).Select(i => Fix(i * 1.2, 1, Start.AddSeconds(i * 0.1))).ToList();

        Assert.Equal(AlignmentStatus.PoorMatch, TrajectoryAligner.Align(line, session).Status);
    }

    [Fact]
    public void Refuses_A_Shift_Larger_Than_Allowed()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Curvy, laps: 2, hz: 10, east: 6), options: new AlignmentOptions { MaxShift = 3 });

        Assert.False(result.IsAligned);
    }

    [Fact]
    public void Removes_An_Antenna_On_The_Side_Of_The_Vehicle()
    {
        // The antenna 0.5 m to the left of the driver: inside in the left corners, outside in the right ones
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));
        var session = Drive(Curvy, laps: 3, hz: 10, east: 2, north: -1, right: -0.5);

        var ignored = TrajectoryAligner.Align(reference, session);
        var declared = TrajectoryAligner.Align(reference, session, new AntennaOffset(0, -0.5));

        Assert.Equal(AlignmentStatus.Ok, declared.Status);
        Assert.Equal(-2, declared.East, 1);
        Assert.Equal(1, declared.North, 1);
        Assert.True(declared.Residual < 0.1, declared.ToString());
        Assert.True(ignored.Residual > 0.3, "Without the antenna the trajectory is 0.5 m off on the corners: " + ignored);
    }

    [Fact]
    public void The_Correction_Puts_The_Positions_On_The_Reference()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));
        var session = Drive(Curvy, laps: 2, hz: 10, east: -3, north: 2, right: 0.4, forward: 0.6);

        var correction = TrajectoryAligner.Align(reference, session, new AntennaOffset(0.6, 0.4)).Correction!;
        var corrected = correction.Apply(session);
        var truth = Drive(Curvy, laps: 2, hz: 10);

        var worst = corrected.Zip(truth, Metres).Skip(1).Take(corrected.Count - 2).Max();
        Assert.True(worst < 0.1, $"Corrected positions within 10 cm of the true ones (worst {worst:0.000} m)");
    }

    [Fact]
    public void The_Correction_Keeps_The_Recorded_Positions()
    {
        var session = Drive(Curvy, laps: 1, hz: 10);
        session[5].Speed = 12.5;
        session[5].Data.Add(1.25);
        var latitude = session[5].Latitude;

        var corrected = new PositionCorrection(1, 1, new AntennaOffset(0, 0.3)).Apply(session);

        Assert.Equal(latitude, session[5].Latitude);
        Assert.NotEqual(latitude, corrected[5].Latitude);
        Assert.Equal(session.Count, corrected.Count);
        Assert.Equal(session[5].Timestamp, corrected[5].Timestamp);
        Assert.Equal(12.5, corrected[5].Speed);
        Assert.Equal(1.25, corrected[5].Data[0]);
        Assert.NotSame(session[5].Data, corrected[5].Data);
    }

    [Fact]
    public void A_Correction_Of_Nothing_Moves_Nothing()
    {
        var session = Drive(Curvy, laps: 1, hz: 10);

        var corrected = PositionCorrection.None.Apply(session);

        Assert.Equal(session.Select(p => (p.Latitude, p.Longitude)), corrected.Select(p => (p.Latitude, p.Longitude)));
    }

    [Fact]
    public void Averaging_Laps_Removes_The_Noise()
    {
        var laps = Enumerable.Range(0, 6).Select(k => (IEnumerable<GeoCoordinates>)Drive(Curvy, laps: 1, hz: 10, noise: 0.5, seed: k)).ToList();
        var truth = ReferenceTrajectory.FromLine(Drive(Curvy, laps: 1, hz: 50));

        var one = ReferenceTrajectory.FromLap(laps[0]);
        var averaged = ReferenceTrajectory.FromLaps(laps);

        Assert.True(Gap(averaged, truth) < Gap(one, truth), $"Averaged {Gap(averaged, truth):0.000} m, one lap {Gap(one, truth):0.000} m");
        // Six laps with a noise of 0.5 m: about 0.5 / sqrt(6) = 0.2 m across the line
        Assert.True(Gap(averaged, truth) < 0.22, $"Averaged {Gap(averaged, truth):0.000} m from the true line");
        Assert.Equal(truth.Length, averaged.Length, truth.Length * 0.01);
    }

    [Fact]
    public void A_Surveyed_Line_Is_Taken_As_It_Is()
    {
        var corners = new[] { Geo(0, 0), Geo(100, 0), Geo(100, 50), Geo(0, 50) };

        var line = ReferenceTrajectory.FromLine(corners);

        Assert.True(line.IsClosed);
        Assert.Equal(300, line.Length, 0.5);
        Assert.Equal(corners[0].Latitude, line.ToCoordinates()[^1].Latitude, 9);
    }

    [Fact]
    public void A_Reference_Needs_A_Lap()
    {
        Assert.Throws<ArgumentException>(() => ReferenceTrajectory.FromLap(new[] { Geo(0, 0), Geo(1, 0) }));
        Assert.Throws<ArgumentNullException>(() => ReferenceTrajectory.FromLap(null!));
    }

    [Fact]
    public void The_Antenna_Is_A_Finite_Offset()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AntennaOffset(double.NaN, 0));
        Assert.True(AntennaOffset.None.IsNone);
        Assert.Equal(new AntennaOffset(0.5, -0.3), new AntennaOffset(0.5, -0.3));
    }

    [Fact]
    public void Follows_A_Gps_Error_That_Moves_During_The_Session()
    {
        // A phone: its error goes from 1 m to 5 m east and from 0 to -2 m north over twenty laps (about 22 minutes)
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));
        var truth = Drive(Curvy, laps: 20, hz: 5);
        var duration = (truth[^1].Timestamp - truth[0].Timestamp).TotalSeconds;
        var session = Moved(truth, t => (1 + (4 * t / duration), -2 * t / duration));

        var constant = TrajectoryAligner.Align(reference, session);
        var drifting = TrajectoryAligner.Align(reference, session, options: new AlignmentOptions { EstimateDrift = true });

        Assert.True(drifting.IsAligned, drifting.ToString());
        Assert.True(drifting.Drift.Count > 10, drifting.ToString());
        var corrected = drifting.Correction!.Apply(session);
        var worst = corrected.Zip(truth, Metres).Skip(1).Take(corrected.Count - 2).Max();
        Assert.True(worst < 0.3, $"Within 30 cm of the true positions all along the session (worst {worst:0.000} m)");
        Assert.True(drifting.Residual < constant.Residual / 3, $"Drift {drifting.Residual:0.000} m, constant {constant.Residual:0.000} m");
    }

    [Fact]
    public void Keeps_A_Constant_Shift_When_The_Error_Does_Not_Move()
    {
        var reference = ReferenceTrajectory.FromLap(Drive(Curvy, laps: 1, hz: 10));

        var result = TrajectoryAligner.Align(reference, Drive(Curvy, laps: 10, hz: 5, east: 2, north: 1, noise: 0.3, seed: 1), options: new AlignmentOptions { EstimateDrift = true });

        Assert.True(result.IsAligned, result.ToString());
        Assert.Empty(result.Drift);
        Assert.Empty(result.Correction!.Drift);
    }

    [Fact]
    public void The_Drift_Is_Interpolated_Between_Its_Points()
    {
        var correction = new PositionCorrection(1, 1, drift: new[] { new DriftPoint(Start.AddSeconds(100), 2, 0), new DriftPoint(Start, 0, 0) });

        Assert.Equal((0.0, 0.0), correction.ShiftAt(Start.AddSeconds(-10)));
        Assert.Equal((1.0, 0.0), correction.ShiftAt(Start.AddSeconds(50)));
        Assert.Equal((2.0, 0.0), correction.ShiftAt(Start.AddSeconds(500)));
        Assert.Equal((1.0, 1.0), new PositionCorrection(1, 1).ShiftAt(Start));
    }

    /// <summary>A closed curve with corners turning both ways: about 1.3 km.</summary>
    private static (double X, double Y) Curvy(double t)
    {
        var a = 2 * Math.PI * t;
        var r = 180 + (45 * Math.Cos(3 * a)) + (20 * Math.Sin(5 * a));
        return (r * Math.Cos(a), r * Math.Sin(a));
    }

    /// <summary>Two straights of 300 m, 8 m apart, joined by two hairpins: about 625 m.</summary>
    private static (double X, double Y) Hairpin(double t)
    {
        const double straight = 300;
        const double radius = 4;
        var half = Math.PI * radius;
        var total = (2 * straight) + (2 * half);
        var s = t * total;
        if (s < straight)
            return (s, 0);

        s -= straight;
        if (s < half)
        {
            var a = (-Math.PI / 2) + (s / radius);
            return (straight + (radius * Math.Cos(a)), radius + (radius * Math.Sin(a)));
        }

        s -= half;
        if (s < straight)
            return (straight - s, 2 * radius);

        s -= straight;
        var b = (Math.PI / 2) + (s / radius);
        return (radius * Math.Cos(b), radius + (radius * Math.Sin(b)));
    }

    /// <summary>
    /// The curve driven at 20 m/s, sampled at <paramref name="hz"/>, with a GPS error: a shift, a noise, and an antenna
    /// <paramref name="forward"/> and <paramref name="right"/> of the driver, who follows the curve exactly.
    /// </summary>
    private static List<GeoTelemetryData> Drive(Func<double, (double X, double Y)> curve, int laps, double hz, double east = 0, double north = 0, double noise = 0, int seed = 0, double right = 0, double forward = 0)
    {
        const double speed = 20;
        var length = 0.0;
        for (var k = 1; k <= 20000; k++)
        {
            var a = curve((k - 1) / 20000.0);
            var b = curve(k / 20000.0);
            length += Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));
        }

        var random = new Random(seed);
        var count = (int)(laps * length / speed * hz);
        var fixes = new List<GeoTelemetryData>(count);
        for (var i = 0; i < count; i++)
        {
            var t = i * speed / hz / length;
            var p = curve(t % 1);
            var q = curve((t + 0.0001) % 1);
            var hx = q.X - p.X;
            var hy = q.Y - p.Y;
            var norm = Math.Sqrt((hx * hx) + (hy * hy));
            hx /= norm;
            hy /= norm;
            var x = p.X + (hx * forward) + (hy * right) + (noise * Gaussian(random));
            var y = p.Y + (hy * forward) - (hx * right) + (noise * Gaussian(random));
            fixes.Add(Fix(x, y, Start.AddSeconds(i / hz), east, north));
        }

        return fixes;
    }

    private static List<GeoTelemetryData> Moved(List<GeoTelemetryData> positions, Func<double, (double East, double North)> error)
    {
        var start = positions[0].Timestamp;
        return positions.Select(p =>
        {
            var (east, north) = error((p.Timestamp - start).TotalSeconds);
            return new GeoTelemetryData(
                p.Latitude + (north / MetresPerDegree),
                p.Longitude + (east / (MetresPerDegree * Math.Cos(Latitude * Math.PI / 180))))
            { Timestamp = p.Timestamp };
        }).ToList();
    }

    private static double Gaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    private static GeoTelemetryData Fix(double x, double y, DateTimeOffset time, double east = 0, double north = 0)
    {
        var geo = Geo(x + east, y + north);
        return new GeoTelemetryData(geo.Latitude, geo.Longitude) { Timestamp = time };
    }

    private static GeoCoordinates Geo(double x, double y) =>
        new (Latitude + (y / MetresPerDegree), Longitude + (x / (MetresPerDegree * Math.Cos(Latitude * Math.PI / 180))));

    private static double Metres(GeoCoordinates a, GeoCoordinates b)
    {
        var dx = (a.Longitude - b.Longitude) * MetresPerDegree * Math.Cos(Latitude * Math.PI / 180);
        var dy = (a.Latitude - b.Latitude) * MetresPerDegree;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>Root mean square distance from the points of one line to the other line (point to segment).</summary>
    private static double Gap(ReferenceTrajectory line, ReferenceTrajectory truth)
    {
        static (double X, double Y) Xy(GeoCoordinates p) =>
            ((p.Longitude - Longitude) * MetresPerDegree * Math.Cos(Latitude * Math.PI / 180), (p.Latitude - Latitude) * MetresPerDegree);

        var target = truth.ToCoordinates().Select(Xy).ToList();
        var squares = line.ToCoordinates().Select(Xy).Select(p =>
        {
            var best = double.MaxValue;
            for (var i = 1; i < target.Count; i++)
            {
                var (ax, ay) = target[i - 1];
                var (dx, dy) = (target[i].X - ax, target[i].Y - ay);
                var l2 = (dx * dx) + (dy * dy);
                var u = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, (((p.X - ax) * dx) + ((p.Y - ay) * dy)) / l2));
                var (ex, ey) = (p.X - (ax + (u * dx)), p.Y - (ay + (u * dy)));
                best = Math.Min(best, (ex * ex) + (ey * ey));
            }

            return best;
        }).ToList();
        return Math.Sqrt(squares.Average());
    }
}
