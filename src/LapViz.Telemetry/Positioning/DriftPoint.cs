using System;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// The shift of a session at one instant, when its GPS error moves during the session (<see cref="PositionCorrection.Drift"/>):
/// metres to add toward the east and the north at <see cref="Time"/>.
/// </summary>
public sealed class DriftPoint
{
    /// <summary>Creates a point of the drift.</summary>
    public DriftPoint(DateTimeOffset time, double east, double north)
    {
        if (double.IsNaN(east) || double.IsInfinity(east) || double.IsNaN(north) || double.IsInfinity(north))
            throw new ArgumentOutOfRangeException(nameof(east), "The shift must be a finite number of metres.");

        Time = time;
        East = east;
        North = north;
    }

    /// <summary>The instant of the shift.</summary>
    public DateTimeOffset Time { get; }

    /// <summary>Metres to add toward the east at <see cref="Time"/>.</summary>
    public double East { get; }

    /// <summary>Metres to add toward the north at <see cref="Time"/>.</summary>
    public double North { get; }

    /// <inheritdoc/>
    public override string ToString() => FormattableString.Invariant($"{Time:HH:mm:ss}: {East:0.00} m east, {North:0.00} m north");
}
