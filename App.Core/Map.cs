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


            return null;
        }
    }
}
