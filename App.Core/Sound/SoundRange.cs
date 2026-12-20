using System.Text.Json.Serialization;

namespace App.Core
{
    //Zasięg dźwięku: jak szybko cichnie z odległością (rolloff w SoundPropagation)
    //Near - detale wnętrz (zegar, kran), Medium - okolica (sygnalizator, pieszy), Far - "latarnie" słyszalne z daleka (fontanna, auto)
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum SoundRange
    {
        Near,
        Medium,
        Far
    }
}
