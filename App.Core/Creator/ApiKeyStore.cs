using System.Diagnostics;

namespace App.Core
{
    //Klucz API gracza w osobnym pliku tekstowym w jego profilu (nie w ustawienia.json - "Przywróć domyślne" go nie kasuje)
    //Klucza nigdy nie czytamy na głos ani nie wypisujemy
    public static class ApiKeyStore
    {
        public const int MinLength = 30;
        public const int MaxLength = 100;

        //Klucz albo null (brak pliku, błąd odczytu, niepoprawna treść)
        public static string? Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                string key = File.ReadAllText(path).Trim();
                return IsValid(key) ? key : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.WriteLine($"Nie można wczytać klucza API: {ex.Message}");
                return null;
            }
        }

        public static bool Save(string path, string key)
        {
            try
            {
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);

                File.WriteAllText(path, key);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.WriteLine($"Nie można zapisać klucza API: {ex.Message}");
                return false;
            }
        }

        public static bool Delete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.WriteLine($"Nie można usunąć klucza API: {ex.Message}");
                return false;
            }
        }

        //Tylko drukowalne znaki ASCII bez spacji (inny znak wywróciłby nagłówek zapytania HTTP)
        public static bool IsValid(string? key)
        {
            return key != null
                && key.Length >= MinLength && key.Length <= MaxLength
                && key.All(c => c >= 33 && c <= 126);
        }
    }
}
