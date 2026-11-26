using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public class Player
    {
        //Pozycja X i Y (środek mapy 200, 200
        public double X { get; set; } = 200;
        public double Y { get; set; } = 200;

        //Kąt obrotu w stopniach
        public double Rotation { get; set; } = 0;

        public Point2D Position => new(X, Y);

        //Kąt do celu wzgledem kierunku patrzenia
        public double RelativeAngleTo(Point2D target)
        {
            Point2D delta = target - Position;
            double absoluteAngle = Math.Atan2(delta.Y, delta.X) * 180.0 / Math.PI;
            double relativeAngle = absoluteAngle - Rotation;

            return ((relativeAngle % 360.0) + 540.0) % 360.0 - 180.0;
        }
    }
}
