using System;
using System.Collections.Generic;

namespace LapViz.Telemetry.Positioning;

/// <summary>Whether a trajectory could be aligned on a reference, or why not.</summary>
public enum AlignmentStatus
{
    /// <summary>Aligned: the shift can be applied.</summary>
    Ok,

    /// <summary>Too few positions in motion near the reference (a short or standing session, no GPS).</summary>
    NotEnoughData,

    /// <summary>The shift found is larger than <see cref="AlignmentOptions.MaxShift"/>.</summary>
    TooFar,

    /// <summary>
    /// Once shifted, the trajectory does not follow the reference: another layout or circuit, a broken GPS, or a
    /// reference without enough corners to fix a shift (a straight line).
    /// </summary>
    PoorMatch,
}

/// <summary>What <see cref="TrajectoryAligner"/> found.</summary>
public sealed class AlignmentResult
{
    internal AlignmentResult(AlignmentStatus status, double east, double north, double residual, int matched, double matchedShare, AntennaOffset antenna, IReadOnlyList<DriftPoint> drift)
    {
        Status = status;
        East = east;
        North = north;
        Residual = residual;
        MatchedPositions = matched;
        MatchedShare = matchedShare;
        Antenna = antenna;
        Drift = drift;
    }

    /// <summary>Whether the trajectory was aligned.</summary>
    public AlignmentStatus Status { get; }

    /// <summary>Whether <see cref="Status"/> is <see cref="AlignmentStatus.Ok"/>.</summary>
    public bool IsAligned => Status == AlignmentStatus.Ok;

    /// <summary>Metres to add toward the east to put the trajectory on the reference (the GPS error, reversed).</summary>
    public double East { get; }

    /// <summary>Metres to add toward the north to put the trajectory on the reference.</summary>
    public double North { get; }

    /// <summary>The length of the shift, in metres.</summary>
    public double Distance => Math.Sqrt((East * East) + (North * North));

    /// <summary>Root mean square distance of the matched positions to the reference once shifted, in metres.</summary>
    public double Residual { get; }

    /// <summary>The positions in motion near the reference once shifted.</summary>
    public int MatchedPositions { get; }

    /// <summary>The share of the positions in motion that are near the reference once shifted (0 to 1).</summary>
    public double MatchedShare { get; }

    /// <summary>The offset of the antenna removed before the alignment.</summary>
    public AntennaOffset Antenna { get; }

    /// <summary>
    /// The shift along the session when <see cref="AlignmentOptions.EstimateDrift"/> found that it moves; empty when it
    /// does not, or was not looked for. <see cref="East"/> and <see cref="North"/> are then the shift of the whole session.
    /// </summary>
    public IReadOnlyList<DriftPoint> Drift { get; }

    /// <summary>The correction to apply to the positions, or null when they could not be aligned.</summary>
    public PositionCorrection? Correction => IsAligned ? new PositionCorrection(East, North, Antenna, Drift) : null;

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant($"{Status}: {East:0.00} m east, {North:0.00} m north, residual {Residual:0.00} m, {MatchedShare:P0} matched") + (Drift.Count > 0 ? $", drift over {Drift.Count} points" : string.Empty);
}
