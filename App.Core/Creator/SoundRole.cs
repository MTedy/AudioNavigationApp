using System.Text.Json.Serialization;

namespace App.Core
{
    //Do czego dźwięk z katalogu może być użyty w mapie
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum SoundRole
    {
        Landmark, //punkt orientacyjny 3D grający w pętli
        Ambient, //tło strefy (AmbientFile)
        Moving //ruchome źródło (pieszy, samochód)
    }
}
