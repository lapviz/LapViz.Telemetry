using System;
using System.Collections.Generic;
using System.Linq;
using LapViz.Telemetry.Domain;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// What to do to the recorded positions of a session to put them in the frame of its circuit: remove the offset of the
/// antenna (it turns with the vehicle), then add a shift toward the east and the north (the GPS error of the session,
/// reversed), or, when the error moves during the session, the shift of its <see cref="Drift"/> at the time of each
/// position. The recorded positions are never changed: <see cref="Apply"/> returns new ones, so the correction can be
/// saved next to the data, replaced or removed.
/// </summary>
public sealed class PositionCorrection
{
    /// <summary>No correction.</summary>
    public static readonly PositionCorrection None = new (0, 0);

    /// <summary>Creates a correction.</summary>
    /// <param name="east">Metres to add toward the east.</param>
    /// <param name="north">Metres to add toward the north.</param>
    /// <param name="antenna">Where the antenna is on the vehicle; null when it is on the reference point.</param>
    /// <param name="drift">The shift at several instants when the error moves during the session; null or empty when it does not.</param>
    public PositionCorrection(double east, double north, AntennaOffset? antenna = null, IEnumerable<DriftPoint>? drift = null)
    {
        if (double.IsNaN(east) || double.IsInfinity(east) || double.IsNaN(north) || double.IsInfinity(north))
            throw new ArgumentOutOfRangeException(nameof(east), "The shift must be a finite number of metres.");

        East = east;
        North = north;
        Antenna = antenna ?? AntennaOffset.None;
        Drift = (drift ?? Enumerable.Empty<DriftPoint>()).Where(p => p != null).OrderBy(p => p.Time).ToList();
    }

    /// <summary>Metres added toward the east.</summary>
    public double East { get; }

    /// <summary>Metres added toward the north.</summary>
    public double North { get; }

    /// <summary>Where the antenna is on the vehicle.</summary>
    public AntennaOffset Antenna { get; }

    /// <summary>
    /// The shift at several instants, in the order of time, when the GPS error moves during the session (a phone: a few
    /// metres over twenty minutes). Between two points the shift is interpolated; before the first and after the last,
    /// it is theirs. Empty: <see cref="East"/> and <see cref="North"/> for the whole session.
    /// </summary>
    public IReadOnlyList<DriftPoint> Drift { get; }

    /// <summary>Whether the correction leaves the positions as they are.</summary>
    public bool IsNone => East == 0 && North == 0 && Antenna.IsNone && Drift.All(p => p.East == 0 && p.North == 0);

    /// <summary>The shift added at <paramref name="time"/>: from <see cref="Drift"/> when there is one, otherwise <see cref="East"/> and <see cref="North"/>.</summary>
    public (double East, double North) ShiftAt(DateTimeOffset time)
    {
        if (Drift.Count == 0)
            return (East, North);

        if (time <= Drift[0].Time)
            return (Drift[0].East, Drift[0].North);

        for (var i = 1; i < Drift.Count; i++)
        {
            if (time <= Drift[i].Time)
            {
                var a = Drift[i - 1];
                var b = Drift[i];
                var span = (b.Time - a.Time).TotalSeconds;
                var u = span > 0 ? (time - a.Time).TotalSeconds / span : 1;
                return (a.East + ((b.East - a.East) * u), a.North + ((b.North - a.North) * u));
            }
        }

        var last = Drift[Drift.Count - 1];
        return (last.East, last.North);
    }

    /// <summary>
    /// The positions corrected, in the same order, each a copy of the recorded one with its latitude and longitude
    /// moved (time, speed, altitude and channels kept). The heading needed by the antenna comes from the positions
    /// themselves, so they must be in the order of time.
    /// </summary>
    public IReadOnlyList<GeoTelemetryData> Apply(IReadOnlyList<GeoTelemetryData> positions)
    {
        if (positions == null)
            throw new ArgumentNullException(nameof(positions));

        var first = positions.FirstOrDefault(p => p != null && !(p.Latitude == 0 && p.Longitude == 0));
        if (first == null || IsNone)
            return positions.Select(Copy).ToList();

        var frame = new LocalFrame(first.Latitude, first.Longitude);
        var corrected = Correct(frame, positions);
        var result = new List<GeoTelemetryData>(positions.Count);
        for (var i = 0; i < positions.Count; i++)
        {
            var copy = Copy(positions[i]);
            if (copy != null && !(copy.Latitude == 0 && copy.Longitude == 0))
            {
                var (latitude, longitude) = frame.ToGeo(corrected[i]);
                copy.Latitude = latitude;
                copy.Longitude = longitude;
            }

            result.Add(copy!);
        }

        return result;
    }

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant($"{East:0.00} m east, {North:0.00} m north, antenna {Antenna}") + (Drift.Count > 0 ? $", drift over {Drift.Count} points" : string.Empty);

    /// <summary>The positions of the reference point of the vehicle, from those of the antenna on the plane.</summary>
    internal static Planar[] RemoveAntenna(IReadOnlyList<Planar> points, IReadOnlyList<double> seconds, AntennaOffset antenna)
    {
        var result = points.ToArray();
        if (antenna.IsNone)
            return result;

        var headings = Kinematics.Headings(points, seconds);
        for (var i = 0; i < result.Length; i++)
            result[i] = antenna.ReferencePoint(points[i], headings[i]);

        return result;
    }

    /// <summary>The positions on the plane and their times, the positions without a fix (0, 0) left out of the headings.</summary>
    internal static (Planar[] Points, double[] Seconds) ToPlane(LocalFrame frame, IReadOnlyList<GeoTelemetryData> positions)
    {
        var points = new Planar[positions.Count];
        var seconds = new double[positions.Count];
        var start = positions.FirstOrDefault(p => p != null)?.Timestamp ?? default;
        for (var i = 0; i < positions.Count; i++)
        {
            var p = positions[i];
            if (p == null)
                continue;

            points[i] = frame.ToPlane(p.Latitude, p.Longitude);
            seconds[i] = (p.Timestamp - start).TotalSeconds;
        }

        return (points, seconds);
    }

    private static GeoTelemetryData Copy(GeoTelemetryData p) => p == null ? null! : new GeoTelemetryData
    {
        Latitude = p.Latitude,
        Longitude = p.Longitude,
        Altitude = p.Altitude,
        Speed = p.Speed,
        Accuracy = p.Accuracy,
        Provider = p.Provider,
        Distance = p.Distance,
        Timestamp = p.Timestamp,
        Data = p.Data == null ? new List<double?>() : new List<double?>(p.Data),
    };

    private Planar[] Correct(LocalFrame frame, IReadOnlyList<GeoTelemetryData> positions)
    {
        var (points, seconds) = ToPlane(frame, positions);
        var valid = Enumerable.Range(0, positions.Count).Where(i => positions[i] != null && !(positions[i].Latitude == 0 && positions[i].Longitude == 0)).ToList();
        var fixedPoints = RemoveAntenna(valid.Select(i => points[i]).ToList(), valid.Select(i => seconds[i]).ToList(), Antenna);
        for (var k = 0; k < valid.Count; k++)
        {
            var (east, north) = ShiftAt(positions[valid[k]].Timestamp);
            points[valid[k]] = fixedPoints[k] + new Planar(east, north);
        }

        return points;
    }
}
