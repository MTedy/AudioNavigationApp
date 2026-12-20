namespace App.Core
{
    //Mapa w postaci, jaką zwraca LLM: ściany i płoty jako pełne odcinki, drzwi osobno (ściany rozcina MapBuilder)
    //Listy mogą przyjść jako null - LLM czasem zwraca null zamiast []
    public class GeneratedMap
    {
        public string MapName { get; set; } = string.Empty;
        public double Width { get; set; }
        public double Height { get; set; }
        public double PlayerStartX { get; set; }
        public double PlayerStartY { get; set; }
        public List<Wall>? Walls { get; set; } //tylko Wall i Fence
        public List<GeneratedDoor>? Doors { get; set; }
        public List<SoundLandmark>? Landmarks { get; set; }
        public List<MapZone>? Zones { get; set; }
        public List<MovingSource>? MovingSources { get; set; }
        public MapGoal? Goal { get; set; }
    }

    //Drzwi leżące na ścianie (poziomej lub pionowej)
    public class GeneratedDoor
    {
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        public bool IsOpen { get; set; }
    }
}
