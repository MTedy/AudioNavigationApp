// Serwer pośredniczący kreatora map "Nawigacja Audio".
// Program wysyła to samo zapytanie co do Interactions API Gemini, ale bez klucza. Worker sprawdza je, składa od nowa
// ze sztywnym modelem, schematem i limitami, dokłada klucz (sekret GEMINI_API_KEY) i zwraca odpowiedź Google.
// Dzięki temu adres z programu nie służy jako darmowy, ogólny dostęp do Gemini.

import SCHEMA from "../schema.json"; // kopia MapPrompt.JsonSchema - po zmianie schematu w programie skopiować i wdrożyć ponownie

const GEMINI_URL = "https://generativelanguage.googleapis.com/v1beta/interactions";
const API_REVISION = "2026-05-20";
const MODEL = "gemini-3.5-flash-lite";
const THINKING_LEVEL = "medium";
const MAX_OUTPUT_TOKENS = 16384;   // mapa to kilka tysięcy tokenów; reszta na myślenie
const MAX_BODY_BYTES = 64 * 1024;
const MAX_SYSTEM_CHARS = 20000;
const MAX_TEXT_CHARS = 20000;
const ALLOWED_STEPS = [1, 3, 5];   // opis, potem (odpowiedź + lista błędów) najwyżej 2 razy
const UPSTREAM_TIMEOUT_MS = 55000; // program czeka 60 s

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (request.method !== "POST" || url.pathname !== "/map")
      return error(404, "not_found");

    if (env.ENABLED !== "true")
      return error(503, "service_disabled");

    // limity: osobno dla adresu IP i wspólny dla wszystkich (chroni dzienny limit darmowego klucza)
    const ip = request.headers.get("CF-Connecting-IP") || "unknown";
    if (!(await env.PER_IP_LIMITER.limit({ key: ip })).success || !(await env.GLOBAL_LIMITER.limit({ key: "global" })).success)
      return error(429, "rate_limit_exceeded");

    // rozmiar liczony po bajtach treści (nagłówek Content-Length może nie istnieć)
    const raw = await request.arrayBuffer();
    if (raw.byteLength > MAX_BODY_BYTES)
      return error(413, "request_too_large");

    let body;
    try {
      body = JSON.parse(new TextDecoder().decode(raw));
    } catch {
      return error(400, "invalid_json");
    }

    const input = validateInput(body);
    if (input === null)
      return error(400, "invalid_request");

    // zapytanie do Google składane od zera - tylko sprawdzone pola
    const upstreamBody = {
      model: MODEL,
      system_instruction: body.system_instruction,
      input,
      response_format: { type: "text", mime_type: "application/json", schema: SCHEMA },
      generation_config: { thinking_level: THINKING_LEVEL, max_output_tokens: MAX_OUTPUT_TOKENS },
      store: false
    };

    let upstream;
    try {
      upstream = await fetch(GEMINI_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "x-goog-api-key": env.GEMINI_API_KEY,
          "Api-Revision": API_REVISION
        },
        body: JSON.stringify(upstreamBody),
        signal: AbortSignal.timeout(UPSTREAM_TIMEOUT_MS)
      });
    } catch {
      return error(504, "upstream_timeout");
    }

    if (upstream.ok)
      return new Response(upstream.body, { status: 200, headers: { "Content-Type": "application/json" } });

    // błędy Google bez szczegółów (nie zdradzamy projektu ani stanu klucza)
    if (upstream.status === 429)
      return error(429, "rate_limit_exceeded");
    if (upstream.status === 503 || upstream.status === 504)
      return error(503, "service_unavailable"); // program raz ponowi
    console.log(`Gemini HTTP ${upstream.status}`); // widoczne tylko w logach Workera
    return error(502, "upstream_error");
  }
};

// Sprawdzenie zapytania: system jako tekst, kroki na zmianę user_input / model_output (pierwszy i ostatni od programu),
// w każdym kroku tylko bloki tekstu. Zwraca kroki przepisane od nowa albo null.
function validateInput(body) {
  if (typeof body !== "object" || body === null)
    return null;

  const system = body.system_instruction;
  if (typeof system !== "string" || system.length === 0 || system.length > MAX_SYSTEM_CHARS)
    return null;

  const steps = body.input;
  if (!Array.isArray(steps) || !ALLOWED_STEPS.includes(steps.length))
    return null;

  const result = [];
  for (let i = 0; i < steps.length; i++) {
    const step = steps[i];
    const expectedType = i % 2 === 0 ? "user_input" : "model_output";
    if (typeof step !== "object" || step === null || step.type !== expectedType || !Array.isArray(step.content) || step.content.length === 0)
      return null;

    const content = [];
    for (const block of step.content) {
      if (typeof block !== "object" || block === null || block.type !== "text" || typeof block.text !== "string"
          || block.text.length === 0 || block.text.length > MAX_TEXT_CHARS)
        return null;
      content.push({ type: "text", text: block.text });
    }
    result.push({ type: expectedType, content });
  }
  return result;
}

function error(status, code) {
  return new Response(JSON.stringify({ error: { code } }), { status, headers: { "Content-Type": "application/json" } });
}
