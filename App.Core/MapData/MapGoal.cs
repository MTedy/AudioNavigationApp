using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    //Cel mapy: mieejsce do którego należy dojść
    public class MapGoal
    {
        public string Name { get; set; } = "Cel";
        public double X { get; set; }
        public double Y { get; set; }

        //Promień wokół celu
        public double Radius { get; set; } = 1.5;

        [JsonIgnore] public Point2D Position => new(X, Y);
    }
}
