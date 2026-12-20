using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    //Ruchome źródło dźwięku z pliku mapy (pieszy, auto) - tylko dźwięk, bez kolizji
    public class MovingSource
    {
        public string Name { get; set; } = string.Empty;
        public string AudioFile { get; set; } = string.Empty;

        //zasięg dźwięku; null = z katalogu dźwięków
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SoundRange? Range { get; set; }

        //Punkty trasy (mogą leżeć poza mapą, np. ulica za krawędzią)
        public List<Point2D> Waypoints { get; set; } = new List<Point2D>();

        public double Speed { get; set; } = 1.4; //m/s
        public MovementMode Mode { get; set; } = MovementMode.Loop;
        public double PauseTime { get; set; } = 2.0; //s - tylko OneWay: cisza przed kolejnym przejazdem
        public double StartOffset { get; set; } = 0.0; //s - o ile źródło jest dalej w swoim cyklu na starcie

        //Długość trasy w metrach (w Loop razem z odcinkiem zamykającym)
        [JsonIgnore]
        public double RouteLength
        {
            get
            {
                double length = 0;
                for (int i = 0; i < SegmentCount; i++)
                    length += Waypoints[i].DistanceTo(SegmentEnd(i));
                return length;
            }
        }

        //Punkt na trasie po przebyciu podanej liczby metrów
        public Point2D PointAt(double distance)
        {
            if (distance <= 0)
                return Waypoints[0];

            for (int i = 0; i < SegmentCount; i++)
            {
                Point2D start = Waypoints[i];
                Point2D end = SegmentEnd(i);
                double segmentLength = start.DistanceTo(end);

                //odcinek zerowy
                if (segmentLength < 1e-9)
                    continue;

                if (distance <= segmentLength)
                    return start + (end - start) * (distance / segmentLength);

                distance -= segmentLength;
            }

            //błąd zaokrąglenia na samym końcu trasy
            return Mode == MovementMode.Loop ? Waypoints[0] : Waypoints[^1];
        }

        //Loop na dodatkowy odcinek: ostatni punkt -> pierwszy
        private int SegmentCount => Mode == MovementMode.Loop ? Waypoints.Count : Waypoints.Count - 1;

        //Koniec i-tego odcinka
        private Point2D SegmentEnd(int i) => Waypoints[(i + 1) % Waypoints.Count];
    }
}
