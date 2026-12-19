using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;

namespace App.Core
{
    //Wczytanie mapy z pliku JSON razem ze sprawdzeniem poprawności (używa gra i lista map w menu)
    public static class MapLoader
    {
        //Mapa z tekstu JSON; false = błąd opisany w error
        public static bool TryParse(string json, [NotNullWhen(true)] out Map? map, out string? error)
        {
            map = null;

            try
            {
                map = JsonSerializer.Deserialize<Map>(json);
            }
            catch (JsonException ex)
            {
                //np. literówka w typie przeszkody
                error = $"Błąd w pliku mapy: {ex.Message}";
                return false;
            }

            if (map == null)
            {
                error = "Pusty plik mapy.";
                return false;
            }

            error = map.Validate();
            if (error != null)
            {
                map = null;
                error = $"Błędna mapa: {error}";
                return false;
            }

            return true;
        }

        //Mapa z pliku; plik mógł zniknąć albo być zablokowany między wylistowaniem a wyborem
        public static bool TryLoad(string filePath, [NotNullWhen(true)] out Map? map, out string? error)
        {
            map = null;
            string json;

            try
            {
                json = File.ReadAllText(filePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error = $"Nie można wczytać mapy: {filePath}: {ex.Message}";
                return false;
            }

            if (!TryParse(json, out map, out error))
            {
                error = $"{filePath}: {error}";
                return false;
            }

            return true;
        }
    }
}
