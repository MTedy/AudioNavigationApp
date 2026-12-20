using System;
using System.IO;

namespace App.UI
{
    //Ścieżki do zasobów - zawsze względem folderu programu (nie katalogu roboczego)
    public static class AssetPaths
    {
        private static readonly string AssetsFolder = Path.Combine(AppContext.BaseDirectory, "Assets");

        //dźwięki: Assets/Sounds (w mapach JSON same nazwy plików, np. "zegar.wav")
        public static string GetSoundPath(string fileName) => Path.Combine(AssetsFolder, "Sounds", fileName);

        //mapy: Assets/Maps
        public static string MapsFolder => Path.Combine(AssetsFolder, "Maps");
        public static string GetMapPath(string fileName) => Path.Combine(MapsFolder, fileName);

        //katalog dźwięków dla kreatora map
        public static string SoundCatalogPath => Path.Combine(AssetsFolder, "Sounds", "katalog.json");

        //dane gracza: %APPDATA%\NawigacjaAudio (ustawienia, klucz API, mapy z kreatora)
        public static string UserDataFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NawigacjaAudio");
        public static string UserMapsFolder => Path.Combine(UserDataFolder, "Mapy");
        public static string ApiKeyPath => Path.Combine(UserDataFolder, "klucz-api.txt");
    }
}
