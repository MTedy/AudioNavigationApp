using System;
using System.Collections.Generic;
using System.Text;

namespace App.UI
{
    //Zapętlony dźwięk stref
    public class AmbientSound
    {
        public string AudioFile { get; }
        public int SourceId { get; }

        public double CurrentGain { get; set; }

        public AmbientSound(string audioFile, int sourceId)
        {
            AudioFile = audioFile;
            SourceId = sourceId;
        }
    }
}
