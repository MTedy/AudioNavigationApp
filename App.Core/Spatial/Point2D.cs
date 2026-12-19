using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public readonly record struct Point2D(double X, double Y)
    {
        public static Point2D operator +(Point2D a, Point2D b) => new(a.X + b.X, a.Y + b.Y);
        public static Point2D operator -(Point2D a, Point2D b) => new(a.X - b.X, a.Y - b.Y);
        public static Point2D operator *(Point2D p, double scale) => new(p.X * scale, p.Y * scale);

        // Długość wektora od (0,0) do punktu
        public double Length => Math.Sqrt(X * X + Y * Y);

        public double DistanceTo(Point2D other) => (this - other).Length;
    }
}
