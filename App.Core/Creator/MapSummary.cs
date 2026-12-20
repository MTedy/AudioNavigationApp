using System.Globalization;

namespace App.Core
{
    //Krótkie streszczenie mapy z kreatora do odczytania mową (kilka sekund - potem gracz słyszy pozycje menu)
    public static class MapSummary
    {
        private const int MaxListedNames = 4; //więcej nazw - tylko liczba
        private static readonly NumberFormatInfo DecimalComma = new NumberFormatInfo { NumberDecimalSeparator = "," };

        //"Mieszkanie, 12 na 8 metrów. Cel: Lodówka. Strefy: Salon, Kuchnia. Punkty dźwiękowe: Radio, Lodówka. Drzwi: 2."
        public static string Describe(Map map)
        {
            var sentences = new List<string>
            {
                $"{map.MapName}, {Number(map.Width)} na {Length(map.Height)}.",
                map.Goal != null ? $"Cel: {map.Goal.Name}." : "Bez celu."
            };

            AddNames(sentences, map.Zones.Select(z => z.Name), "Strefy", "strefa", "strefy", "stref");
            AddNames(sentences, map.Landmarks.Select(l => l.Name), "Punkty dźwiękowe", "punkt dźwiękowy", "punkty dźwiękowe", "punktów dźwiękowych");

            int doors = map.Walls.Count(w => w.Type == WallType.Door);
            if (doors > 0)
                sentences.Add($"Drzwi: {doors}.");

            AddNames(sentences, map.MovingSources.Select(s => s.Name), "Ruchome źródła", "ruchome źródło", "ruchome źródła", "ruchomych źródeł");

            return string.Join(" ", sentences);
        }

        //"Strefy: Salon, Kuchnia." albo przy wielu nazwach "7 stref."
        private static void AddNames(List<string> sentences, IEnumerable<string> names, string label, string one, string few, string many)
        {
            List<string> list = names.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();

            if (list.Count == 0)
                return;

            sentences.Add(list.Count <= MaxListedNames
                ? $"{label}: {string.Join(", ", list)}."
                : $"{SpeechFormat.Count(list.Count, one, few, many)}.");
        }

        private static string Number(double value) => value.ToString("0.#", DecimalComma);

        //"8 metrów", "12,5 metra"
        private static string Length(double meters)
        {
            if (Math.Abs(meters - Math.Round(meters)) < 1e-9)
                return SpeechFormat.Meters((int)Math.Round(meters));

            return $"{Number(meters)} metra";
        }
    }
}
