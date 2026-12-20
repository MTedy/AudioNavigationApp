namespace App.Core
{
    //Co robi pozycja menu po zatwierdzeniu
    public enum MenuCommand
    {
        StartMap, //uruchomienie mapy (ścieżka w MenuItem.MapPath)
        Quit,     //zamknięcie programu
        Resume,   //powrót z pauzy do gry
        Restart,  //mapa od nowa
        MainMenu, //wyjście z gry do menu głównego
        Settings, //wejście do ustawień
        ResetSettings, //przywrócenie ustawień domyślnych
        Back,     //wyjście z podmenu (to samo co Escape - co dalej, decyduje widok menu)
        ChooseMap, //wejście do wyboru mapy
        Creator,  //wejście do kreatora map
        ApiKey,   //wklejenie klucza API ze schowka (ustawienia)
        DeleteApiKey, //usunięcie klucza API (ustawienia)
        SaveAndPlay,  //kreator: zapis nowej mapy i gra
        SaveMap,      //kreator: sam zapis nowej mapy
        RepeatSummary, //kreator: ponowne podsumowanie mapy
        DiscardMap,   //kreator: odrzucenie nowej mapy
        None      //pozycja bez zatwierdzania (ustawienie zmieniane strzałkami w lewo i w prawo)
    }
}
