using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public class Map
    {        
        public string MapName { get; set; } = "Bez nazwy";

        //Granice mapy
        public double Width { get; set; }
        public double Height { get; set; }

        //Pozycja początkowa
        public double PlayerStartX { get; set; }
        public double PlayerStartY { get; set; }

        //Lista punktów dźwiękowych na mapie
        public List<SoundLandmark> Landmarks { get; set; } = new List<SoundLandmark>();

        //Lista ścian (przeszkody blokujące ruch i tłumiące dźwięk)
        public List<Wall> Walls { get; set; } = new List<Wall>();

        //Cel mapy (null = swobodna eksploracja)
        public MapGoal? Goal { get; set; }

        //Strefy mapy
        public List<MapZone> Zones {  get; set; } = new List<MapZone>();

        //Ruchome źródła dźwięku (piesi, auta)
        public List<MovingSource> MovingSources { get; set; } = new List<MovingSource>();

        //Sprawdzenie poprawności mapy
        public string? Validate()
        {
            if (Width <= 0 || Height <= 0)
                return "Wymiary mapy muszą być większe od zera";

            if (PlayerStartX < 0 || PlayerStartX > Width || PlayerStartY < 0 || PlayerStartY > Height)
                return "Pozycja startowa gracza jest poza mapą";

            if (Landmarks != null)
            {
                foreach (var landmark in Landmarks)
                {
                    if (string.IsNullOrWhiteSpace(landmark.AudioFile))
                    {
                        return $"Punkt dźwiękowy -{landmark.Name}- nie ma pliku dźwiękowego";
                    }

                    if (landmark.Range is SoundRange range && !Enum.IsDefined(range))
                        return $"Punkt dźwiękowy -{landmark.Name}- ma nieznany zasięg";
                }
            }

            if (Walls != null)
            {
                foreach(var wall in Walls)
                {
                    if (!Enum.IsDefined(wall.Type))
                    {
                        return $"Ściana ({wall.StartX}, {wall.StartY}) - ({wall.EndX}, {wall.EndY}) ma nieznany typ";
                    }

                    if (wall.IsOpen && wall.Type != WallType.Door)
                    {
                        return $"Ściana ({wall.StartX}, {wall.StartY}) - ({wall.EndX}, {wall.EndY}) ma IsOpen, a nie jest drzwiami";
                    }
                }
            }
            
            if (Goal != null)
            {
                if (string.IsNullOrWhiteSpace(Goal.Name))
                    return "Cel musi mieć nazwę";

                if (Goal.Radius <= 0)
                    return "Promień celu musi być większy od zera";

                if (Goal.X < 0 || Goal.X > Width || Goal.Y < 0 || Goal.Y > Height)
                    return "Cel jest poza mapą";

                Point2D start = new(PlayerStartX, PlayerStartY);
                if (start.DistanceTo(Goal.Position) <= Goal.Radius)
                    return "Start gracza leży w promieniu celu";
            }

            if (Zones != null)
            {
                foreach (var zone in Zones)
                {
                    if (zone == null)
                        return "Na liscie stref jest pusta strefa";

                    if (string.IsNullOrWhiteSpace(zone.Name))
                        return "Strefa musi mieć nazwę";

                    if (zone.Areas == null || zone.Areas.Count == 0)
                        return $"Strefa -{zone.Name}- nie ma żadnego prostokąta";

                    foreach (var area in zone.Areas)
                    {
                        if (area == null)
                            return $"Strefa -{zone.Name}- ma pusty prostokąt";

                        if (area.Width <= 0 || area.Height <= 0)
                            return $"Strefa -{zone.Name}- ma prostokąt o zerowym lub ujemnym rozmiarze";

                        if (area.X < 0 || area.Y < 0 || area.X + area.Width > Width || area.Y + area.Height > Height)
                            return $"Strefa -{zone.Name}- wychodzi poza mapę";
                    }
                }
            }

            //Punkty trasy mogą leżeć poza mapą
            if (MovingSources != null)
            {
                foreach (var source in MovingSources)
                {
                    if (source == null)
                        return "Na liście ruchomych źródeł jest puste źródło";

                    if (string.IsNullOrWhiteSpace(source.Name))
                        return "Ruchome źródło musi mieć nazwę";

                    if (string.IsNullOrWhiteSpace(source.AudioFile))
                        return $"Ruchome źródło -{source.Name}- nie ma pliku dźwiękowego";

                    if (!Enum.IsDefined(source.Mode))
                        return $"Ruchome źródło -{source.Name}- ma nieznany tryb ruchu";

                    if (source.Range is SoundRange range && !Enum.IsDefined(range))
                        return $"Ruchome źródło -{source.Name}- ma nieznany zasięg";

                    if (source.Speed <= 0)
                        return $"Ruchome źródło -{source.Name}- musi mieć prędkość większą od zera";

                    if (source.PauseTime < 0 || source.StartOffset < 0)
                        return $"Ruchome źródło -{source.Name}- ma ujemną pauzę lub przesunięcie startu";

                    if (source.Waypoints == null || source.Waypoints.Count < 2)
                        return $"Ruchome źródło -{source.Name}- musi mieć co najmniej dwa punkty trasy";

                    //np. dwa razy ten sam punkt
                    if (source.RouteLength < 1e-6)
                        return $"Trasa ruchomego źródła -{source.Name}- ma zerową długość";
                }
                  
            }

            return null;
        }
    }
}
