namespace App.Core
{
    //Błąd połączenia z LLM: Message = krótki komunikat do odczytania graczowi, Details = szczegóły techniczne (bez klucza API)
    public class MapLlmException : Exception
    {
        public string? Details { get; }

        public MapLlmException(string message, string? details = null, Exception? inner = null)
            : base(message, inner)
        {
            Details = details;
        }
    }
}
