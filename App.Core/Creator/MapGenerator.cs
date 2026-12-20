using System.Text.Json;

namespace App.Core
{
    //Kreator map: opis słowny → LLM → MapBuilder → MapChecker; przy błędach LLM dostaje ich listę i poprawia (do 3 prób)
    public class MapGenerator
    {
        public const int MaxAttempts = 3;

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly IMapLlmClient _client;
        private readonly SoundCatalog _catalog;

        public MapGenerator(IMapLlmClient client, SoundCatalog catalog)
        {
            _client = client;
            _catalog = catalog;
        }

        //progress dostaje numer próby (np. do komunikatu „Poprawiam mapę, próba 2 z 3”)
        public async Task<GenerationResult> GenerateAsync(string description, IProgress<int>? progress, CancellationToken cancellationToken)
        {
            string systemPrompt = MapPrompt.BuildSystemPrompt(_catalog);
            var messages = new List<LlmMessage> { new(LlmRole.User, MapPrompt.DescriptionMessage(description)) };
            List<string> errors = new();

            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                progress?.Report(attempt);

                //wyjątki (sieć, klucz, anulowanie) przerywają od razu - nie zużywają prób
                string reply = await _client.CompleteAsync(systemPrompt, messages, MapPrompt.JsonSchema, cancellationToken);
                messages.Add(new LlmMessage(LlmRole.Assistant, reply));

                Map? map = Process(reply, _catalog, out errors);
                if (map != null)
                    return new GenerationResult(map, attempt, errors);

                messages.Add(new LlmMessage(LlmRole.User, MapPrompt.FixMessage(errors)));
            }

            return new GenerationResult(null, MaxAttempts, errors);
        }

        //Odpowiedź LLM → gotowa mapa albo null i lista błędów
        public static Map? Process(string reply, SoundCatalog catalog, out List<string> errors)
        {
            errors = new List<string>();
            GeneratedMap? generated;

            try
            {
                generated = JsonSerializer.Deserialize<GeneratedMap>(StripCodeFence(reply), JsonOptions);
            }
            catch (JsonException ex)
            {
                errors.Add($"Odpowiedź nie jest poprawnym JSON: {ex.Message}");
                return null;
            }

            if (generated == null)
            {
                errors.Add("Pusta odpowiedź - zwróć całą mapę w JSON.");
                return null;
            }

            Map? map = MapBuilder.Build(generated, catalog, errors);
            if (map == null)
                return null;

            errors.AddRange(MapChecker.Check(map));
            return errors.Count == 0 ? map : null;
        }

        //Usunięcie ```json ... ```, gdyby model mimo schematu otoczył odpowiedź blokiem kodu
        private static string StripCodeFence(string text)
        {
            string trimmed = text.Trim();
            if (!trimmed.StartsWith("```"))
                return trimmed;

            int firstLineEnd = trimmed.IndexOf('\n');
            int lastFence = trimmed.LastIndexOf("```");
            if (firstLineEnd < 0 || lastFence <= firstLineEnd)
                return trimmed;

            return trimmed.Substring(firstLineEnd + 1, lastFence - firstLineEnd - 1).Trim();
        }
    }
}
