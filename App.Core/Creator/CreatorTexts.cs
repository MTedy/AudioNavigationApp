namespace App.Core
{
    //Komunikaty mowy kreatora map
    public static class CreatorTexts
    {
        public const string Title = "Kreator map";
        public const string Intro =
            "Kreator map. Opisz słowami miejsce, na przykład: mieszkanie z kuchnią i dwoma pokojami, celem jest lodówka. " +
            "Enter tworzy mapę, F1 pomoc.";
        public const string ReturnedIntro = "Opis mapy. Popraw go i naciśnij Enter.";
        public const string EmptyDescription = "Najpierw wpisz opis mapy.";
        public const string EmptyField = "Pole opisu jest puste.";
        public const string NoApiKey = "Brak klucza API. Wklej go w Ustawieniach.";
        public const string NoCatalog = "Nie udało się wczytać katalogu dźwięków.";
        public const string Started = "Tworzę mapę. To może potrwać do minuty. Escape przerywa.";
        public const string StillWorking = "Nadal tworzę mapę.";
        public const string AlreadyWorking = "Mapa jest w trakcie tworzenia. Escape przerywa.";
        public const string Cancelled = "Przerwano.";
        public const string Failed = "Nie udało się stworzyć poprawnej mapy. Spróbuj opisać ją prościej.";
        public const string Unexpected = "Wystąpił nieoczekiwany błąd.";

        public const string ResultTitle = "Mapa gotowa";
        public const string SaveAndPlayText = "Zapisz i zagraj";
        public const string SaveText = "Zapisz";
        public const string RepeatSummaryText = "Powtórz podsumowanie";
        public const string BackToDescriptionText = "Wróć do opisu";
        public const string DiscardText = "Odrzuć";
        public const string Saved = "Mapa zapisana. Znajdziesz ją w wyborze mapy.";
        public const string SaveFailed = "Nie udało się zapisać mapy.";
        public const string Discarded = "Mapa odrzucona.";

        public const string ApiKeySet = "Własny klucz API: ustawiony";
        public const string ApiKeyMissing = "Własny klucz API: brak";
        public const string DeleteApiKeyText = "Usuń własny klucz API";
        public const string ApiKeySaved = "Klucz API zapisany.";
        public const string ApiKeyInvalid = "W schowku nie ma klucza API. Skopiuj klucz i spróbuj ponownie.";
        public const string ApiKeySaveFailed = "Nie udało się zapisać klucza API.";
        public const string ApiKeyDeleted = "Klucz API usunięty.";

        public static string Attempt(int attempt, int maxAttempts) => $"Poprawiam mapę, próba {attempt} z {maxAttempts}.";
    }
}
