using System;

namespace LapViz.Telemetry.Positioning;

/// <summary>
/// An equirectangular projection around a point: metres toward the east and the north. Over the few kilometres of a
/// circuit its error stays under a millimetre per metre, far below the GPS error it is used to measure.
/// </summary>
internal sealed class LocalFrame
{
    /// <summary>Metres per degree of latitude, the value used by the other tools of LapViz for the same conversions.</summary>
    public const double MetresPerDegree = 111_320;

    private readonly double _metresPerDegreeEast;

    public LocalFrame(double latitude, double longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
        var cos = Math.Cos(latitude * Math.PI / 180);
        _metresPerDegreeEast = MetresPerDegree * (Math.Abs(cos) < 1e-9 ? 1e-9 : cos);
    }

    public double Latitude { get; }

    public double Longitude { get; }

    public Planar ToPlane(double latitude, double longitude) =>
        new ((longitude - Longitude) * _metresPerDegreeEast, (latitude - Latitude) * MetresPerDegree);

    public (double Latitude, double Longitude) ToGeo(Planar point) =>
        (Latitude + (point.Y / MetresPerDegree), Longitude + (point.X / _metresPerDegreeEast));
}
