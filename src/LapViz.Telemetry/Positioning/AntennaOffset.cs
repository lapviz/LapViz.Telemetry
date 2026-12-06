using System;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// Where the GPS antenna sits on the vehicle, from its reference point (the seat of the driver): metres forward and to
/// the right. On a kart the antenna may be the lap timer itself on the steering wheel, or a separate antenna on the
/// floor pan, on the left or the right, or behind the seat.
/// </summary>
/// <remarks>
/// Unlike the error of the GPS, which is a shift fixed toward the east and the north, this offset turns with the
/// heading of the vehicle: an antenna 0.4 m to the left is 0.4 m inside in a left corner and 0.4 m outside in a right
/// one, so no shift of the whole trajectory removes it. It is declared rather than measured: a constant lateral offset
/// cannot be told from a driver who always drives a little to one side.
/// </remarks>
public sealed class AntennaOffset : IEquatable<AntennaOffset>
{
    /// <summary>An antenna on the reference point.</summary>
    public static readonly AntennaOffset None = new (0, 0);

    /// <summary>Creates an offset.</summary>
    /// <param name="forward">Metres in front of the reference point (negative: behind it).</param>
    /// <param name="right">Metres to the right of the reference point (negative: to the left).</param>
    public AntennaOffset(double forward, double right)
    {
        if (double.IsNaN(forward) || double.IsInfinity(forward) || double.IsNaN(right) || double.IsInfinity(right))
            throw new ArgumentOutOfRangeException(nameof(forward), "The offset of the antenna must be a finite number of metres.");

        Forward = forward;
        Right = right;
    }

    /// <summary>Metres in front of the reference point (negative: behind it).</summary>
    public double Forward { get; }

    /// <summary>Metres to the right of the reference point (negative: to the left).</summary>
    public double Right { get; }

    /// <summary>Whether the antenna is on the reference point.</summary>
    public bool IsNone => Forward == 0 && Right == 0;

    /// <inheritdoc/>
    public bool Equals(AntennaOffset? other) => other is not null && other.Forward == Forward && other.Right == Right;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as AntennaOffset);

    /// <inheritdoc/>
    public override int GetHashCode() => (Forward, Right).GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => FormattableString.Invariant($"{Forward:0.###} m forward, {Right:0.###} m right");

    /// <summary>The position of the reference point when the antenna is at <paramref name="antenna"/> heading <paramref name="heading"/> (a unit vector).</summary>
    internal Planar ReferencePoint(Planar antenna, Planar heading) => antenna - (heading * Forward) - (heading.Right * Right);
}
