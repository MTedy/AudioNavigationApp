using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using App.Core;

namespace App.UI
{
    //Połączenie z Gemini (Interactions API): wprost z kluczem gracza albo przez serwer pośredniczący programu (proxy/, bez klucza)
    //Bezstanowo (store: false) - cała rozmowa wysyłana w każdym zapytaniu
    public class GeminiMapClient : IMapLlmClient
    {
        public const string DefaultModel = "gemini-3.5-flash-lite"; //3.8 i 3.6 Flash w testach (12.2026) często przeciążone
        public const string DefaultThinkingLevel = "medium"; //geometria wymaga myślenia; low = szybciej, więcej poprawek
        private const string GeminiEndpoint = "https://generativelanguage.googleapis.com/v1beta/interactions";

        //adres Workera z folderu proxy/ (wdrożenie: proxy/README.md); pusty = kreator tylko z własnym kluczem gracza
        public const string DefaultProxyUrl = "https://nawigacja-audio-kreator.navigacja-audio.workers.dev/map";
        private const string ApiRevision = "2026-05-20";
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

        //Jeden klient na cały program; limit czasu liczony osobno dla każdego zapytania
        private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        private readonly string? _apiKey; //null = przez serwer pośredniczący (klucz jest na serwerze)
        private readonly string _endpoint;
        private readonly string _model;
        private readonly string _thinkingLevel;

        //Wprost do Gemini z kluczem gracza
        public GeminiMapClient(string apiKey, string model = DefaultModel, string thinkingLevel = DefaultThinkingLevel)
            : this(apiKey.Trim(), GeminiEndpoint, model, thinkingLevel)
        {
        }

        private GeminiMapClient(string? apiKey, string endpoint, string model, string thinkingLevel)
        {
            _apiKey = apiKey;
            _endpoint = endpoint;
            _model = model;
            _thinkingLevel = thinkingLevel;
        }

        //Przez serwer pośredniczący (model i schemat i tak ustawia serwer)
        public static GeminiMapClient ForProxy(string proxyUrl) => new(null, proxyUrl, DefaultModel, DefaultThinkingLevel);

        private bool IsProxy => _apiKey == null;

        public async Task<string> CompleteAsync(string systemPrompt, IReadOnlyList<LlmMessage> messages, string jsonSchema, CancellationToken cancellationToken)
        {
            if (!IsProxy && string.IsNullOrEmpty(_apiKey))
                throw new MapLlmException("Brak klucza API. Wpisz go w ustawieniach.");

            string requestBody = BuildBody(systemPrompt, messages, jsonSchema);

            var (status, body) = await SendAsync(requestBody, cancellationToken);
            if (status == HttpStatusCode.ServiceUnavailable)
            {
                //serwer chwilowo przeciążony - jedno ciche ponowienie
                Debug.WriteLine("Gemini: 503, ponawiam za chwilę.");
                await Task.Delay(RetryDelay, cancellationToken);
                (status, body) = await SendAsync(requestBody, cancellationToken);
            }

            if ((int)status < 200 || (int)status > 299)
                throw ErrorFor(status, body);

            return ReadText(body);
        }

        //Jedno wysłanie zapytania (każde ma własny limit czasu) - kod HTTP i treść odpowiedzi
        private async Task<(HttpStatusCode Status, string Body)> SendAsync(string requestBody, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
            {
                Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
            };
            //klucz tylko w tym zapytaniu (zmiana klucza w ustawieniach działa od razu)
            if (_apiKey != null)
                request.Headers.Add("x-goog-api-key", _apiKey);
            request.Headers.Add("Api-Revision", ApiRevision);

            //limit czasu połączony z anulowaniem przez gracza (Escape)
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);

            try
            {
                using HttpResponseMessage response = await Http.SendAsync(request, timeout.Token);
                string body = await response.Content.ReadAsStringAsync(timeout.Token);
                return (response.StatusCode, body);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new MapLlmException("Serwer nie odpowiedział na czas.");
            }
            catch (HttpRequestException ex)
            {
                throw new MapLlmException("Brak połączenia z internetem.", ex.Message, ex);
            }
        }

        //Treść zapytania
        private string BuildBody(string systemPrompt, IReadOnlyList<LlmMessage> messages, string jsonSchema)
        {
            var input = new JsonArray();
            foreach (LlmMessage message in messages)
            {
                input.Add(new JsonObject
                {
                    ["type"] = message.Role == LlmRole.User ? "user_input" : "model_output",
                    ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = message.Text })
                });
            }

            var body = new JsonObject
            {
                ["model"] = _model,
                ["system_instruction"] = systemPrompt,
                ["input"] = input,
                ["response_format"] = new JsonObject
                {
                    ["type"] = "text",
                    ["mime_type"] = "application/json",
                    ["schema"] = JsonNode.Parse(jsonSchema)
                },
                ["generation_config"] = new JsonObject { ["thinking_level"] = _thinkingLevel },
                ["store"] = false //nic nie zostaje zapisane po stronie Google
            };

            return body.ToJsonString();
        }

        //Tekst odpowiedzi: ostatni krok model_output, tylko bloki "text" (bez bloków myślenia)
        private static string ReadText(string body)
        {
            try
            {
                JsonNode? root = JsonNode.Parse(body);
                string? status = root?["status"]?.GetValue<string>();
                if (status != "completed")
                    throw new MapLlmException("Odpowiedź serwera jest niepełna. Spróbuj krótszego opisu.", $"status: {status}");

                JsonNode? output = root?["steps"]?.AsArray().LastOrDefault(step => step?["type"]?.GetValue<string>() == "model_output");
                string text = string.Concat(output?["content"]?.AsArray()
                    .Where(block => block?["type"]?.GetValue<string>() == "text")
                    .Select(block => block?["text"]?.GetValue<string>()) ?? Enumerable.Empty<string?>());

                if (string.IsNullOrWhiteSpace(text))
                    throw new MapLlmException("Serwer zwrócił pustą odpowiedź.");

                return text;
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is FormatException)
            {
                throw new MapLlmException("Nie udało się odczytać odpowiedzi serwera.", ex.Message, ex);
            }
        }

        //Komunikat dla gracza według kodu HTTP; szczegóły tylko do Debug (treść błędu z serwera, bez klucza)
        private MapLlmException ErrorFor(HttpStatusCode status, string body)
        {
            int code = (int)status;
            string details = $"HTTP {code}: {Shorten(body)}";
            Debug.WriteLine($"Gemini: {details}");

            //zły klucz w praktyce przychodzi jako 400 z powodem API_KEY_INVALID (nie 401, jak w dokumentacji)
            //przez serwer pośredniczący gracz nie ma klucza - taki komunikat by go zmylił
            bool invalidKey = !IsProxy && (code is 401 or 403 || body.Contains("API_KEY_INVALID"));

            string message = code switch
            {
                _ when invalidKey => "Nieprawidłowy klucz API.",
                429 => "Przekroczony limit zapytań. Spróbuj za minutę.",
                >= 500 when IsProxy => "Serwer kreatora map nie odpowiada. Spróbuj później.",
                >= 500 => "Serwer Gemini nie odpowiada. Spróbuj później.",
                _ => "Błąd generowania mapy."
            };
            return new MapLlmException(message, details);
        }

        private static string Shorten(string text) => text.Length <= 500 ? text : text[..500] + "…";
    }
}
