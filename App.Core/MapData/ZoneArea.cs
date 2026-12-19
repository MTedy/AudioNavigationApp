using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Prostokąt sfery
    public class ZoneArea
    {
        public double X {  get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }

        //Czy punkt leży w prostokącie
        public bool Contains(Point2D point)
        {
            return point.X >= X && point.X <= X + Width && point.Y >= Y && point.Y <= Y + Height;
        }
    }
}
