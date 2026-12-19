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
            "Zmiany zapisują się same. Escape wraca do menu głównego. Ctrl ucisza mowę.";

        public const string GameHelp =
            "W i S idą do przodu i do tyłu. A i D robią krok w bok. Q i E obracają. " +
            "Spacja otwiera i zamyka drzwi. C mówi, gdzie jest cel. V opisuje otoczenie. Escape otwiera pauzę. Ctrl ucisza mowę.";
    }
}
