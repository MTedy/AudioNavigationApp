namespace App.Core
{
    //Połączenie z modelem językowym - w Core tylko interfejs (testy na udawanym kliencie, HTTP w App.UI)
    public interface IMapLlmClient
    {
        //Odpowiedź modelu jako tekst (JSON zgodny ze schematem)
        //Błędy sieci, klucza API i anulowanie zgłaszane wyjątkiem - generator ich nie ponawia
        Task<string> CompleteAsync(string systemPrompt, IReadOnlyList<LlmMessage> messages, string jsonSchema, CancellationToken cancellationToken);
    }
}
