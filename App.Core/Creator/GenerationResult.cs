namespace App.Core
{
    //Wynik kreatora: mapa (null = nie udało się) i liczba prób (do pomiarów skuteczności)
    public record GenerationResult(Map? Map, int Attempts, IReadOnlyList<string> Errors);
}
