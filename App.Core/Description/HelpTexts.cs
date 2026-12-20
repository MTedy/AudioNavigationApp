namespace App.Core
{
    //Pomoc pod klawiszem F1 (pełne zdania - czytniki i SAPI czytają je naturalnie)
    public static class HelpTexts
    {
        public const string MenuHelp =
            "Strzałki w górę i w dół wybierają pozycję. Home i End przenoszą na początek i koniec listy. " +
            "Enter zatwierdza. Ctrl ucisza mowę.";

        public const string MenuEscapeHelp = "Escape wraca do gry."; //tylko w pauzie, z której można wrócić

        public const string MapMenuHelp = MenuHelp + " Escape wraca do menu głównego.";

        public const string SettingsHelp =
            "Strzałki w górę i w dół wybierają ustawienie. Strzałki w lewo i w prawo zmieniają wartość. " +
            "Zmiany zapisują się same. Na pozycji Własny klucz API Enter wkleja klucz ze schowka. Własny klucz z Google AI Studio " +
            "nie jest konieczny, kreator map korzysta z serwera programu; przydaje się, gdy serwer jest przeciążony. " +
            "Escape wraca do menu głównego. Ctrl ucisza mowę.";

        public const string CreatorHelp =
            "Wpisz w polu opis miejsca, które chcesz ćwiczyć: pomieszczenia, drzwi, dźwięki i cel. Enter tworzy mapę. " +
            "F2 czyta wpisany opis. Escape wraca do menu głównego, a w trakcie tworzenia przerywa. " +
            "Mapę tworzy sztuczna inteligencja Gemini, dlatego potrzebny jest internet.";

        public const string CreatorResultHelp = MenuHelp + " Escape wraca do opisu, żeby go poprawić.";

        public const string GameHelp =
            "W i S idą do przodu i do tyłu. A i D robią krok w bok. Q i E obracają. " +
            "Spacja otwiera i zamyka drzwi. C mówi, gdzie jest cel. V opisuje otoczenie. Escape otwiera pauzę. Ctrl ucisza mowę.";
    }
}
