using System.Linq;
using LapViz.Telemetry.Positioning;

namespace LapViz.Telemetry.IO;

/// <summary>The correction of the positions of the session (<see cref="LapVizSessionInfo.Antenna"/>, <see cref="LapVizSessionInfo.Alignment"/>).</summary>
public sealed partial class LapVizFile
{
    /// <summary>
    /// The correction that puts the recorded positions in the frame of the circuit: the antenna of the session and its
    /// alignment. Null when the file has neither. Apply it to the positions read from the file
    /// (<see cref="PositionCorrection.Apply"/>); the samples of the file stay as recorded.
    /// </summary>
    public PositionCorrection? GetPositionCorrection()
    {
        var alignment = Session.Alignment;
        if (alignment == null && Session.Antenna == null)
            return null;

        var drift = alignment?.Drift?.Where(p => p != null).Select(p => new DriftPoint(Session.Start.AddTicks((long)(p.Time * System.TimeSpan.TicksPerSecond)), p.East, p.North));
        return new PositionCorrection(alignment?.East ?? 0, alignment?.North ?? 0, Session.Antenna, drift);
    }

    /// <summary>
    /// Writes a correction of the positions in the session: its antenna and its alignment. The samples are not changed.
    /// Null removes both.
    /// </summary>
    /// <param name="correction">The correction, from <see cref="TrajectoryAligner"/> or saved by a person.</param>
    /// <param name="source">How it was found: <c>"auto"</c>, <c>"manual"</c>, or another word.</param>
    /// <param name="reference">The reference it was found against (an identifier and version chosen by the application).</param>
    public void SetPositionCorrection(PositionCorrection? correction, string? source = null, string? reference = null)
    {
        if (correction == null)
        {
            Session.Antenna = null;
            Session.Alignment = null;
            return;
        }

        Session.Antenna = correction.Antenna.IsNone ? null : correction.Antenna;
        Session.Alignment = correction.East == 0 && correction.North == 0 && correction.Drift.Count == 0
            ? null
            : new LapVizAlignment
            {
                East = correction.East,
                North = correction.North,
                Source = source,
                Reference = reference,
                Drift = correction.Drift.Select(p => new LapVizDriftPoint { Time = (p.Time - Session.Start).TotalSeconds, East = p.East, North = p.North }).ToList(),
            };
    }
}
