using App.Core;
using System;
using System.Collections.Generic;
using System.Text;

namespace App.UI
{
    //Zapętlony dźwięk ruchomego źródła
    public class MovingSound
    {
        public MovingSourceState State {  get; }
        public int SourceId { get; }
        public double Rolloff { get; } //zasięg dźwięku (ten sam w OpenAL i w obliczeniach drogi)

        //wygładzona głośność z okluzji
        public double CurrentGain { get; set; } = 1.0;

        public MovingSound(MovingSourceState state, int sourceId, double rolloff)
        {
            State = state;
            SourceId = sourceId;
            Rolloff = rolloff;
        }
    }
}
