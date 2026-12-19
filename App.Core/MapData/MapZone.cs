using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Strefa mapy (pomieszczenie, korytarz, chodnik, park...) złożona z jednego lub kilku prostokątów
    public class MapZone
    {
        public string Name { get; set; } = string.Empty;

        //Dźwięk tła strefy (brak = cisza)
        public string? AmbientFile { get; set; }

        //Prostokąty strefy (np.pokój w kształcie L (dwa prostokąty))
        public List<ZoneArea> Areas { get; set; } = new List<ZoneArea>();
    }
}
