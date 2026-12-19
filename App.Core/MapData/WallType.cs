using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace App.Core
{
    //Typ przeszkody
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum WallType
    {
        Wall, //ściana - mocno tłumi
        Fence, //płot - blokuje ruch ale nie dźwięk
        Door //drzwi - zamknięte blokują ruch i tłumią dźwięk
    }
}
