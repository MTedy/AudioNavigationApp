using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    public class SoundLandmark
    {
        public string Name { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public string AudioFile { get; set; } = string.Empty;

        //zasięg dźwięku; null = z katalogu dźwięków (np. zegar-cel w hali nadpisany na Far)
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SoundRange? Range { get; set; }
                
        //pozycja nie zapisywana do JSON
        [JsonIgnore] public Point2D Position => new(X, Y);
    }
}
