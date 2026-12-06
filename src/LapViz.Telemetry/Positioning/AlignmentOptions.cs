namespace LapViz.Telemetry.Positioning;

/// <summary>
/// The limits of <see cref="TrajectoryAligner"/>. The defaults suit a GPS of a lap timer or a phone on a circuit; they
/// are provisional until measured on many sessions.
/// </summary>
public sealed class AlignmentOptions
{
    /// <summary>The largest GPS error looked for, in metres. A larger shift is <see cref="AlignmentStatus.TooFar"/>.</summary>
    public double MaxShift { get; set; } = 15;

    /// <summary>
    /// A position further than this from the reference, once shifted, is not on the same piece of track (pit lane,
    /// paddock, an excursion) and is left out, in metres.
    /// </summary>
    public double MatchRadius { get; set; } = 6;

    /// <summary>
    /// The largest angle between the heading of a position and the reference where it is matched, in degrees. On a
    /// karting track a straight often runs a few metres from another one driven the other way.
    /// </summary>
    public double MaxHeadingDifference { get; set; } = 45;

    /// <summary>Positions slower than this are left out (standing, pit lane), in metres per second.</summary>
    public double MinSpeed { get; set; } = 3;

    /// <summary>The most positions used, taken evenly over the session: more add time, not precision.</summary>
    public int MaxPositions { get; set; } = 4000;

    /// <summary>Fewer matched positions than this is <see cref="AlignmentStatus.NotEnoughData"/>.</summary>
    public int MinMatchedPositions { get; set; } = 30;

    /// <summary>A smaller share of the moving positions matched, once shifted, is <see cref="AlignmentStatus.PoorMatch"/>.</summary>
    public double MinMatchedShare { get; set; } = 0.6;

    /// <summary>A larger root mean square distance to the reference, once shifted, is <see cref="AlignmentStatus.PoorMatch"/>, in metres.</summary>
    public double MaxResidual { get; set; } = 1.5;

    /// <summary>
    /// Whether to look for a GPS error that moves during the session (a phone: a few metres over twenty minutes) and
    /// follow it (<see cref="AlignmentResult.Drift"/>). Off by default: the error of a lap timer stays nearly constant.
    /// </summary>
    public bool EstimateDrift { get; set; }

    /// <summary>
    /// The length of the windows the drift is measured over, in seconds: long enough to hold a lap, whose corners fix
    /// the shift along the track.
    /// </summary>
    public double DriftWindowSeconds { get; set; } = 90;

    /// <summary>Time between the centres of two windows of the drift, in seconds.</summary>
    public double DriftStepSeconds { get; set; } = 30;

    /// <summary>The drift is kept only when one of its points is at least this far from the shift of the whole session, in metres.</summary>
    public double MinDrift { get; set; } = 0.2;
}
