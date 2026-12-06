namespace LapViz.Telemetry.Positioning;

/// <summary>
/// The limits of <see cref="TrajectoryAligner"/>.
/// </summary>
/// <remarks>
/// The defaults were measured on 121 sessions of 10 Hz kart lap timers on six circuits, each aligned on the best laps
/// of another session of its circuit: shifts of 1.2 m (median) to 4.3 m, a residual of 0.7 to 1.3 m (the line of a
/// kart changes from lap to lap), more than 90 % of the positions matched. The sessions refused had a residual over
/// 1.8 m or fewer than 80 % of their positions matched: another layout, or a GPS much noisier than the others. Not yet
/// measured on phones, cars or bikes.
/// </remarks>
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
    public double MinMatchedShare { get; set; } = 0.8;

    /// <summary>A larger root mean square distance to the reference, once shifted, is <see cref="AlignmentStatus.PoorMatch"/>, in metres.</summary>
    public double MaxResidual { get; set; } = 1.75;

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

    /// <summary>
    /// The drift is kept only when one of its points is at least this far from the shift of the whole session, in
    /// metres. The shift of one window varies by about half a metre with the line driven, without any drift.
    /// </summary>
    public double MinDrift { get; set; } = 0.5;

    /// <summary>
    /// The drift is kept only when it lowers the residual by at least this share (0 to 1): on the 10 Hz lap timers
    /// measured, a drift found in nearly every session lowered it by 5 % or less, while a real drift of a few metres
    /// lowered it by 20 to 45 %.
    /// </summary>
    public double MinDriftGain { get; set; } = 0.1;
}
