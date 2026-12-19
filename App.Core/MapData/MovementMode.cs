using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    //Tryb ruchu źródła po trasie
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum MovementMode
    {
        Loop, //zamknięta trasa - po ostatnim punkcie wraca do pierwszego (2 punkty = tam i z powrotem)
        OneWay
    }
}
