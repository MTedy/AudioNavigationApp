using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    public class Wall
    {
        //Współrzędne początku i końca ściany (odcinek kolizji)
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }

        //Typ przeszkody (brak pola w json = zwykła ściana)
        public WallType Type { get; set; } = WallType.Wall;

        //Czy drzwi są otwarte
        public bool IsOpen { get; set; } = false;

        //Dostęp do końców ściany
        [JsonIgnore] public Point2D Start => new(StartX, StartY);
        [JsonIgnore] public Point2D End => new(EndX, EndY);

        //Pełna przegroda dla dźwięku
        [JsonIgnore] public bool IsSoundBarrier => IsSolid && Type != WallType.Fence;

        //Czy przeszkoda blokuje ruch i dźwięk
        [JsonIgnore] public bool IsSolid => !(Type == WallType.Door && IsOpen);
    }
}
