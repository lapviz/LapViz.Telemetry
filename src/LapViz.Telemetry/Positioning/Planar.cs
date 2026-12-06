using System;

namespace LapViz.Telemetry.Positioning;

/// <summary>A point or a vector on the local plane of a circuit, in metres toward the east (X) and the north (Y).</summary>
internal readonly struct Planar
{
    public Planar(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; }

    public double Y { get; }

    public double Length => Math.Sqrt((X * X) + (Y * Y));

    /// <summary>The same direction with a length of one; zero stays zero.</summary>
    public Planar Unit
    {
        get
        {
            var length = Length;
            return length > 0 ? new Planar(X / length, Y / length) : default;
        }
    }

    /// <summary>The vector turned a quarter to the right (clockwise): the right side of a vehicle going this way.</summary>
    public Planar Right => new (Y, -X);

    public static Planar operator +(Planar a, Planar b) => new (a.X + b.X, a.Y + b.Y);

    public static Planar operator -(Planar a, Planar b) => new (a.X - b.X, a.Y - b.Y);

    public static Planar operator *(Planar a, double k) => new (a.X * k, a.Y * k);

    public static double Dot(Planar a, Planar b) => (a.X * b.X) + (a.Y * b.Y);
}
