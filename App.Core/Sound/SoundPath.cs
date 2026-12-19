using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Wynik propagacji: gdzie ustawić źródło w OpenAL i z jaką głośnością
    public readonly record struct SoundPath(Point2D VirtualPosition, bool IsOccluded, double Gain);
    
}
