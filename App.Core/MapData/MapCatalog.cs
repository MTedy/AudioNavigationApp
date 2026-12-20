using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace App.Core
{
    //Lista poprawnych map w folderze (do menu)
    public static class MapCatalog
    {
        //Mapy z kolejnych folderów (np. wbudowane, potem własne gracza); brak folderu = brak map z niego
        public static List<MapEntry> Find(params string[] folders)
        {
            var maps = new List<MapEntry>();

            foreach (string folder in folders)
                maps.AddRange(FindIn(folder));

            return maps;
        }

        //Pliki *.json posortowane po nazwie; błędne mapy pominięte (powód w oknie Output w VS)
        private static List<MapEntry> FindIn(string folder)
        {
            var maps = new List<MapEntry>();
            string[] files;

            try
            {
                if (!Directory.Exists(folder))
                    return maps;

                files = Directory.GetFiles(folder, "*.json");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.WriteLine($"Nie można odczytać folderu map: {folder}: {ex.Message}");
                return maps;
            }

            //GetFiles nie gwarantuje kolejności; sort bez rozszerzenia ("mapa" przed "mapa-2" - łącznik jest przed kropką)
            Array.Sort(files, (first, second) => StringComparer.OrdinalIgnoreCase.Compare(
                Path.GetFileNameWithoutExtension(first), Path.GetFileNameWithoutExtension(second)));

            foreach (string file in files)
            {
                if (!MapLoader.TryLoad(file, out Map? map, out string? error))
                {
                    Debug.WriteLine($"Pominięta mapa: {error}");
                    continue;
                }

                //pusta nazwa w JSON - w menu nazwa pliku (inaczej mowa powie samo "1 z 2")
                string name = string.IsNullOrWhiteSpace(map.MapName)
                    ? Path.GetFileNameWithoutExtension(file)
                    : map.MapName;

                maps.Add(new MapEntry(name, file));
            }

            return maps;
        }
    }
}
