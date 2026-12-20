using System.Text;

namespace App.Core
{
    //Teksty dla LLM: instrukcja systemowa (zasady + dźwięki + przykłady), schemat odpowiedzi, wiadomości
    public static class MapPrompt
    {
        //Instrukcja systemowa: zasady, dźwięki z katalogu w podziale na role, przykłady
        public static string BuildSystemPrompt(SoundCatalog catalog)
        {
            var text = new StringBuilder();
            text.AppendLine(Rules);
            AppendSounds(text, catalog, SoundRole.Landmark, "Punkty dźwiękowe (Landmarks.AudioFile)");
            AppendSounds(text, catalog, SoundRole.Ambient, "Tła stref (Zones.AmbientFile; pusty tekst = cisza)");
            AppendSounds(text, catalog, SoundRole.Moving, "Ruchome źródła (MovingSources.AudioFile)");
            text.AppendLine();
            text.AppendLine("PRZYKŁAD 1 – mieszkanie z drzwiami:");
            text.AppendLine(ExampleRoom);
            text.AppendLine();
            text.AppendLine("PRZYKŁAD 2 – ulica z parkiem za płotem:");
            text.AppendLine(ExampleStreet);
            return text.ToString();
        }

        public static string DescriptionMessage(string description)
        {
            return $"Zaprojektuj mapę według opisu: {description.Trim()}";
        }

        //Prośba o poprawkę z listą wszystkich błędów
        public static string FixMessage(IEnumerable<string> errors)
        {
            var text = new StringBuilder("Mapa ma błędy. Popraw je i zwróć całą mapę od nowa:");
            foreach (string error in errors)
                text.AppendLine().Append("- ").Append(error);
            return text.ToString();
        }

        private static string RangeName(SoundRange range) => range switch
        {
            SoundRange.Near => "bliski",
            SoundRange.Far => "daleki",
            _ => "średni"
        };

        private static void AppendSounds(StringBuilder text, SoundCatalog catalog, SoundRole role, string title)
        {
            text.AppendLine();
            text.AppendLine($"{title} – używaj tylko tych plików:");
            foreach (SoundInfo sound in catalog.WithRole(role))
            {
                //zasięg tylko dla dźwięków w przestrzeni (tło strefy gra wszędzie tak samo)
                string range = role == SoundRole.Ambient ? string.Empty : $", zasięg {RangeName(sound.Range)}";
                text.AppendLine($"- {sound.File} – {sound.Name} ({sound.Category}{range}): {sound.Description}");
            }
        }

        private const string Rules = """
            Projektujesz mapy do gry audio, w której osoba niewidoma ćwiczy orientację w przestrzeni wyłącznie słuchem.
            Gracz chodzi po mapie 2D i słyszy w słuchawkach punkty dźwiękowe 3D, tło strefy, w której stoi, oraz komunikat
            z nazwą strefy przy wejściu do niej. Klawiszem może zapytać o kierunek i odległość do celu.

            UKŁAD WSPÓŁRZĘDNYCH: metry; (0, 0) to lewy górny róg; X rośnie w prawo (na wschód), Y rośnie W DÓŁ (na południe).

            ZASADY (liczby w JSON z kropką dziesiętną):
            1. Mapa: Width i Height to liczby całkowite od 5 do 80 m (zwykle 10–40). Krótka nazwa po polsku, bez numerów.
            2. Walls: pełne odcinki ścian (Type "Wall" – blokuje ruch i mocno tłumi dźwięk) i płotów (Type "Fence" – blokuje
               ruch, dźwięk przechodzi). Tylko poziome lub pionowe, końce na wielokrotnościach 0.5 m. Wspólną ścianę dwóch
               pomieszczeń wpisz raz. Nie stawiaj ścian na granicach mapy (x = 0, x = Width, y = 0, y = Height) – granica
               działa jak ściana. Każdy koniec ściany wewnętrznej dochodzi do granicy mapy albo do innej ściany –
               bez szczelin (wąska szczelina to nie przejście; przejście ma co najmniej 2 m).
            3. Doors: drzwi leżą na ścianie typu Wall (nie wycinaj ich w ścianie – zrobi to program). Mają tę samą stałą
               współrzędną co ściana (na pionowej StartX = EndX = X ściany, na poziomej StartY = EndY = Y ściany) i mieszczą
               się w jej długości. Szerokość 1–2 m, końce na wielokrotnościach 0.5 m, co najmniej 0.5 m od narożnika
               i od prostopadłej ściany. IsOpen true/false. W płocie zamiast drzwi zostaw przerwę między dwoma odcinkami.
            4. Przejścia i korytarze mają co najmniej 2 m szerokości. Budynek lub pomieszczenie to ZAMKNIĘTY prostokąt ścian
               (bok może leżeć na granicy mapy) z co najmniej jednymi drzwiami; drzwi budynku przy ulicy prowadzą na chodnik,
               nie na jezdnię. Ściany nie przecinają jezdni ani chodnika. Do każdej strefy musi dać się wejść ze startu.
            5. PlayerStart i Goal: co najmniej 1 m od granicy mapy i od ścian. Punkty dźwiękowe: co najmniej 0.5 m od ścian
               i co najmniej 1 m od startu.
               Do celu musi dać się dojść ze startu.
            6. Goal: zwykle jest; Name po polsku, Radius 1–2 m, co najmniej 3 m od startu. Gdy opis mówi, że mapa ma być
               bez celu (swobodne zwiedzanie), wpisz "Goal": null i nie wymyślaj celu. Cel może leżeć przy punkcie
               dźwiękowym o dźwięku ciągłym albo być cichy. Dźwięk okresowy nie może być jedynym prowadzeniem do celu.
            7. Pliki dźwięków: używaj WYŁĄCZNIE nazw plików z list poniżej, każdego tylko w jego roli (punkt, tło, ruchome).
               Nie wymyślaj nazw. Strefa bez tła: AmbientFile = "".
            8. Landmarks: 2–4 na otwartej przestrzeni, 1–2 na pomieszczenie, najwyżej 10 na mapę; każdy o innej barwie;
               dobierz głośność do miejsca (cichy dźwięk tylko w małym pomieszczeniu). Zasięg: bliski – słychać tylko w tym
               samym pomieszczeniu (detale wnętrz), średni – okolica kilkunastu metrów, daleki – słychać z daleka; do celu na
               dużej mapie prowadzi dźwięk o zasięgu średnim lub dalekim.
            9. Zones: prostokąty X, Y, Width, Height na wielokrotnościach 0.5 m. Width i Height to WYMIARY prostokąta, a nie
               współrzędne końca: X + Width <= Width mapy, Y + Height <= Height mapy. Strefa może mieć kilka prostokątów.
               Wygrywa pierwsza pasująca strefa – mniejsze wpisuj przed większymi. Nazwy krótkie po polsku (czyta je
               syntezator). Pomieszczenia jako strefy; dobrze, gdy strefy pokrywają całą mapę.
            10. MovingSources: samochód – Mode "OneWay", trasa zaczyna się i kończy co najmniej 10 m poza mapą, Speed 8–14,
               PauseTime 5–20; pieszy – Mode "Loop", Speed 1–1.5. Trasa ma co najmniej 2 różne punkty
               i nie przecina ścian, płotów ani drzwi: pieszy idzie chodnikiem, samochód jezdnią. Ruchome źródła nie
               zderzają się z graczem. Gdy scena nie potrzebuje ruchu (np. wnętrze), zostaw pustą listę [].
            11. Odpowiadasz wyłącznie obiektem JSON zgodnym ze schematem.
            """;

        private const string ExampleRoom = """
            {"MapName":"Mieszkanie","Width":10,"Height":8,"PlayerStartX":3,"PlayerStartY":4,
             "Walls":[{"StartX":1,"StartY":1,"EndX":9,"EndY":1,"Type":"Wall"},{"StartX":1,"StartY":7,"EndX":9,"EndY":7,"Type":"Wall"},
              {"StartX":1,"StartY":1,"EndX":1,"EndY":7,"Type":"Wall"},{"StartX":9,"StartY":1,"EndX":9,"EndY":7,"Type":"Wall"},
              {"StartX":5,"StartY":1,"EndX":5,"EndY":7,"Type":"Wall"}],
             "Doors":[{"StartX":5,"StartY":3.5,"EndX":5,"EndY":4.5,"IsOpen":false}],
             "Landmarks":[{"Name":"Radio","X":2,"Y":2,"AudioFile":"radio.wav"},{"Name":"Lodówka","X":7.5,"Y":2,"AudioFile":"lodowka.wav"}],
             "Zones":[{"Name":"Pokój","AmbientFile":"tlo_mieszkania.wav","Areas":[{"X":1,"Y":1,"Width":4,"Height":6}]},
              {"Name":"Kuchnia","AmbientFile":"","Areas":[{"X":5,"Y":1,"Width":4,"Height":6}]}],
             "MovingSources":[],
             "Goal":{"Name":"Lodówka","X":7.5,"Y":2,"Radius":1.5}}
            """;

        private const string ExampleStreet = """
            {"MapName":"Skwer","Width":30,"Height":20,"PlayerStartX":3,"PlayerStartY":1.5,
             "Walls":[{"StartX":0,"StartY":3,"EndX":8,"EndY":3,"Type":"Wall"},{"StartX":8,"StartY":0,"EndX":8,"EndY":3,"Type":"Wall"},
              {"StartX":0,"StartY":14,"EndX":13,"EndY":14,"Type":"Fence"},{"StartX":17,"StartY":14,"EndX":30,"EndY":14,"Type":"Fence"}],
             "Doors":[{"StartX":3,"StartY":3,"EndX":4.5,"EndY":3,"IsOpen":false}],
             "Landmarks":[{"Name":"Zegar","X":6,"Y":1.5,"AudioFile":"zegar_wahadlowy.wav"},
              {"Name":"Sygnalizator","X":15,"Y":4.5,"AudioFile":"sygnalizator.wav"},{"Name":"Fontanna","X":15,"Y":17.5,"AudioFile":"fontanna.wav"}],
             "Zones":[{"Name":"Dom","AmbientFile":"tlo_mieszkania.wav","Areas":[{"X":0,"Y":0,"Width":8,"Height":3}]},
              {"Name":"Przejście dla pieszych","AmbientFile":"ulica_tlo.wav","Areas":[{"X":13,"Y":5,"Width":4,"Height":6}]},
              {"Name":"Jezdnia","AmbientFile":"ulica_tlo.wav","Areas":[{"X":0,"Y":5,"Width":30,"Height":6}]},
              {"Name":"Chodnik","AmbientFile":"ulica_tlo.wav","Areas":[{"X":0,"Y":0,"Width":30,"Height":5},{"X":0,"Y":11,"Width":30,"Height":3}]},
              {"Name":"Park","AmbientFile":"park_tlo.wav","Areas":[{"X":0,"Y":14,"Width":30,"Height":6}]}],
             "MovingSources":[{"Name":"Samochód","AudioFile":"auto.wav","Mode":"OneWay","Speed":10,"PauseTime":10,"StartOffset":0,
              "Waypoints":[{"X":-15,"Y":8},{"X":45,"Y":8}]},
              {"Name":"Pieszy","AudioFile":"pieszy.wav","Mode":"Loop","Speed":1.4,"PauseTime":0,"StartOffset":0,
              "Waypoints":[{"X":2,"Y":12.5},{"X":28,"Y":12.5}]}],
             "Goal":{"Name":"Fontanna","X":15,"Y":17.5,"Radius":1.5}}
            """;

        //Schemat odpowiedzi (structured output): prosty JSON Schema bez oneOf; null tylko dla Goal (mapa bez celu)
        public const string JsonSchema = """
            {
              "type": "object",
              "properties": {
                "MapName": { "type": "string" },
                "Width": { "type": "number" },
                "Height": { "type": "number" },
                "PlayerStartX": { "type": "number" },
                "PlayerStartY": { "type": "number" },
                "Walls": { "type": "array", "items": { "type": "object", "properties": {
                  "StartX": { "type": "number" }, "StartY": { "type": "number" }, "EndX": { "type": "number" }, "EndY": { "type": "number" },
                  "Type": { "type": "string", "enum": ["Wall", "Fence"] } },
                  "required": ["StartX", "StartY", "EndX", "EndY", "Type"] } },
                "Doors": { "type": "array", "items": { "type": "object", "properties": {
                  "StartX": { "type": "number" }, "StartY": { "type": "number" }, "EndX": { "type": "number" }, "EndY": { "type": "number" },
                  "IsOpen": { "type": "boolean" } },
                  "required": ["StartX", "StartY", "EndX", "EndY", "IsOpen"] } },
                "Landmarks": { "type": "array", "items": { "type": "object", "properties": {
                  "Name": { "type": "string" }, "X": { "type": "number" }, "Y": { "type": "number" }, "AudioFile": { "type": "string" } },
                  "required": ["Name", "X", "Y", "AudioFile"] } },
                "Zones": { "type": "array", "items": { "type": "object", "properties": {
                  "Name": { "type": "string" }, "AmbientFile": { "type": "string" },
                  "Areas": { "type": "array", "items": { "type": "object", "properties": {
                    "X": { "type": "number" }, "Y": { "type": "number" }, "Width": { "type": "number" }, "Height": { "type": "number" } },
                    "required": ["X", "Y", "Width", "Height"] } } },
                  "required": ["Name", "AmbientFile", "Areas"] } },
                "MovingSources": { "type": "array", "items": { "type": "object", "properties": {
                  "Name": { "type": "string" }, "AudioFile": { "type": "string" },
                  "Mode": { "type": "string", "enum": ["Loop", "OneWay"] },
                  "Speed": { "type": "number" }, "PauseTime": { "type": "number" }, "StartOffset": { "type": "number" },
                  "Waypoints": { "type": "array", "items": { "type": "object", "properties": {
                    "X": { "type": "number" }, "Y": { "type": "number" } }, "required": ["X", "Y"] } } },
                  "required": ["Name", "AudioFile", "Mode", "Speed", "PauseTime", "StartOffset", "Waypoints"] } },
                "Goal": { "type": ["object", "null"], "properties": {
                  "Name": { "type": "string" }, "X": { "type": "number" }, "Y": { "type": "number" }, "Radius": { "type": "number" } },
                  "required": ["Name", "X", "Y", "Radius"] }
              },
              "required": ["MapName", "Width", "Height", "PlayerStartX", "PlayerStartY", "Walls", "Doors", "Landmarks", "Zones", "MovingSources", "Goal"]
            }
            """;
    }
}
