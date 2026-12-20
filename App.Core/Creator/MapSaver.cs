using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace App.Core
{
    //Zapis mapy z kreatora do folderu map gracza (nazwa pliku z nazwy mapy, bez nadpisywania)
    public static class MapSaver
    {
        public const int MaxFileNameLength = 40;
        private const string FallbackName = "mapa";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping //polskie litery czytelne w pliku
        };

        //nazwy zarezerwowane w Windows
        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "con", "prn", "aux", "nul",
            "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9"
        };

        //Ścieżka zapisanego pliku; błędy zapisu (IOException, UnauthorizedAccessException) obsługuje wywołujący
        public static string Save(Map map, string folder)
        {
            Directory.CreateDirectory(folder);

            string baseName = FileNameFor(map.MapName);
            string path = Path.Combine(folder, baseName + ".json");
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(folder, $"{baseName}-{i}.json");

            File.WriteAllText(path, JsonSerializer.Serialize(map, Options));
            return path;
        }

        //"Mała kuchnia!" -> "mala-kuchnia"
        public static string FileNameFor(string? mapName)
        {
            var name = new StringBuilder();

            foreach (char c in (mapName ?? string.Empty).ToLowerInvariant())
            {
                char latin = WithoutPolishLetters(c);

                if (char.IsAsciiLetterOrDigit(latin))
                    name.Append(latin);
                else if (name.Length > 0 && name[^1] != '-')
                    name.Append('-'); //spacje i inne znaki - jeden łącznik
            }

            string result = name.ToString().Trim('-');
            if (result.Length > MaxFileNameLength)
                result = result[..MaxFileNameLength].TrimEnd('-');

            return result.Length == 0 || ReservedNames.Contains(result) ? FallbackName : result;
        }

        private static char WithoutPolishLetters(char c)
        {
            switch (c)
            {
                case 'ą': return 'a';
                case 'ć': return 'c';
                case 'ę': return 'e';
                case 'ł': return 'l';
                case 'ń': return 'n';
                case 'ó': return 'o';
                case 'ś': return 's';
                case 'ź':
                case 'ż': return 'z';
                default: return c;
            }
        }
    }
}
