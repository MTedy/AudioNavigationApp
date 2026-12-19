using App.Core;
using System;
using System.Collections.Generic;
using System.Text;

namespace App.UI
{
    //Zapętlony dźwięk punktu orientacyjnego
    public class LandmarkSound
    {
        public SoundLandmark Landmark { get; }
        public int SourceId { get; }

        //głośność ustawiona w openAl - dąży płynnie do głośności docelowej
        public double CurrentGain { get; set; } = 1.0;

        public LandmarkSound(SoundLandmark landmark, int sourceId)
        {
            Landmark = landmark;
            SourceId = sourceId;
        }
    }
}
