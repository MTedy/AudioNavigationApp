using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace App.Core
{
    //Lista poprawnych map w folderze (do menu)
    public static class MapCatalog
    {
        //Pliki *.json posortowane po nazwie; błędne mapy pominięte (powód w oknie Output w VS)
        public static List<MapEntry> Find(string folder)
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

            //GetFiles nie gwarantuje kolejności
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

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
