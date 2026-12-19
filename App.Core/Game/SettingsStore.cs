using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace App.Core
{
    //Zapis i odczyt ustawień gracza (plik JSON; ścieżkę podaje UI, testy używają katalogu tymczasowego)
    public static class SettingsStore
    {
        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions { WriteIndented = true };

        //Brak pliku albo błąd - ustawienia domyślne (program zawsze startuje)
        public static GameSettings Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return new GameSettings();

                GameSettings settings = JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(path)) ?? new GameSettings();
                settings.Normalize();
                return settings;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                Debug.WriteLine($"Nie można wczytać ustawień: {path}: {ex.Message}");
                return new GameSettings();
            }
        }

        //false = nie udało się zapisać (powód w oknie Output w VS); gra działa dalej
        public static bool Save(string path, GameSettings settings)
        {
            try
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);

                File.WriteAllText(path, JsonSerializer.Serialize(settings, WriteOptions));
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.WriteLine($"Nie można zapisać ustawień: {path}: {ex.Message}");
                return false;
            }
        }
    }
}
