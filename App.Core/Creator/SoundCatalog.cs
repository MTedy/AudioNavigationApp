using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;

namespace App.Core
{
    //Katalog dźwięków dostępnych dla kreatora map (Assets/Sounds/katalog.json)
    public class SoundCatalog
    {
        public IReadOnlyList<SoundInfo> Sounds { get; }

        private SoundCatalog(List<SoundInfo> sounds)
        {
            Sounds = sounds;
        }

        //Dźwięk po nazwie pliku; wielkość liter bez znaczenia (Windows, a LLM lubi zmieniać pierwszą literę)
        public SoundInfo? Find(string file)
        {
            return Sounds.FirstOrDefault(s => string.Equals(s.File, file, StringComparison.OrdinalIgnoreCase));
        }

        //Dźwięki o danej roli (osobne listy w prompcie)
        public IEnumerable<SoundInfo> WithRole(SoundRole role)
        {
            return Sounds.Where(s => s.Role == role);
        }

        //Katalog z tekstu JSON; false = błąd opisany w error
        public static bool TryParse(string json, [NotNullWhen(true)] out SoundCatalog? catalog, out string? error)
        {
            catalog = null;
            List<SoundInfo?>? sounds;

            try
            {
                sounds = JsonSerializer.Deserialize<List<SoundInfo?>>(json);
            }
            catch (JsonException ex)
            {
                //np. literówka w nazwie roli
                error = $"Błąd w katalogu dźwięków: {ex.Message}";
                return false;
            }

            if (sounds == null || sounds.Count == 0)
            {
                error = "Pusty katalog dźwięków.";
                return false;
            }

            error = Validate(sounds);
            if (error != null)
            {
                error = $"Błędny katalog dźwięków: {error}";
                return false;
            }

            catalog = new SoundCatalog(sounds.OfType<SoundInfo>().ToList()); //po Validate i tak bez null
            return true;
        }

        //Katalog z pliku; dodatkowo każdy plik dźwięku musi leżeć w tym samym folderze co katalog
        public static bool TryLoad(string filePath, [NotNullWhen(true)] out SoundCatalog? catalog, out string? error)
        {
            catalog = null;
            string json;

            try
            {
                json = File.ReadAllText(filePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error = $"Nie można wczytać katalogu dźwięków: {filePath}: {ex.Message}";
                return false;
            }

            if (!TryParse(json, out SoundCatalog? parsed, out error))
                return false;

            string folder = Path.GetDirectoryName(filePath) ?? string.Empty;
            foreach (SoundInfo sound in parsed.Sounds)
            {
                if (!File.Exists(Path.Combine(folder, sound.File)))
                {
                    error = $"Brak pliku dźwięku z katalogu: {sound.File}";
                    return false;
                }
            }

            catalog = parsed;
            return true;
        }

        //Opis pierwszego błędu albo null
        private static string? Validate(List<SoundInfo?> sounds)
        {
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SoundInfo? sound in sounds)
            {
                //np. [ {...}, null ] w pliku
                if (sound == null)
                    return "pusty wpis w katalogu.";

                if (string.IsNullOrWhiteSpace(sound.File))
                    return "dźwięk bez nazwy pliku.";

                //sama nazwa pliku: bez folderów, spacji na brzegach i niedozwolonych znaków
                if (Path.GetFileName(sound.File) != sound.File || sound.File != sound.File.Trim()
                    || sound.File is "." or ".." || sound.File.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    return $"niepoprawna nazwa pliku: {sound.File}";

                if (string.IsNullOrWhiteSpace(sound.Name) || string.IsNullOrWhiteSpace(sound.Category) || string.IsNullOrWhiteSpace(sound.Description))
                    return $"niepełny opis dźwięku: {sound.File}";

                if (!Enum.IsDefined(sound.Role))
                    return $"nieznana rola dźwięku: {sound.File}";

                if (!Enum.IsDefined(sound.Range))
                    return $"nieznany zasięg dźwięku: {sound.File}";

                if (!files.Add(sound.File))
                    return $"powtórzony plik: {sound.File}";
            }

            return null;
        }
    }
}
