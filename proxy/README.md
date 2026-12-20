# Serwer pośredniczący kreatora map

Mały program na Cloudflare Workers. Kreator map w aplikacji wysyła do niego opis mapy, a serwer dokłada klucz Gemini
i przekazuje zapytanie do Google. Dzięki temu gracz nie musi mieć własnego klucza, a klucz autora nie trafia do programu.

Serwer przyjmuje tylko zapytania kreatora: sam ustawia model, schemat mapy i limit długości odpowiedzi, a liczbę zapytań
ogranicza do 6 na minutę z jednego adresu IP i 20 na minutę łącznie (limity przybliżone, liczone osobno w każdej lokalizacji Cloudflare).

Pliki:
- `src/worker.js` – kod serwera,
- `schema.json` – schemat mapy, kopia `MapPrompt.JsonSchema` (po zmianie schematu w programie skopiować go tutaj i wdrożyć ponownie),
- `wrangler.jsonc` – ustawienia (nazwa, limity, włącznik `ENABLED`).

## Wdrożenie (jednorazowo)

Potrzebne: darmowe konto Cloudflare (bez karty) i Node.js.

1. W folderze `proxy` zaloguj się: `npx wrangler login` (otworzy się przeglądarka).
2. Wdróż: `npx wrangler deploy`. Na końcu pojawi się adres, np. `https://nawigacja-audio-kreator.<twoja-nazwa>.workers.dev`.
3. Dodaj klucz Gemini jako sekret: `npx wrangler secret put GEMINI_API_KEY` i wklej klucz, gdy zapyta.
   Klucz jest przechowywany zaszyfrowany na Cloudflare; nie wpisywać go do żadnego pliku w repozytorium.
4. W programie wpisz adres z kroku 2 z dopiskiem `/map` do stałej `DefaultProxyUrl` w `App.UI/Creator/GeminiMapClient.cs`
   i zbuduj program ponownie.

Własny klucz wpisany przez gracza w Ustawieniach ma pierwszeństwo przed serwerem.

## Utrzymanie

- Logi: `npx wrangler tail` (serwer zapisuje tylko kod błędu Google, bez treści zapytań).
- Wyłączenie bez usuwania: w `wrangler.jsonc` ustaw `"ENABLED": "false"` i wdróż ponownie. Usunięcie: `npx wrangler delete`.
- Darmowy plan Workers: 100 000 zapytań dziennie. Ograniczeniem jest raczej dzienny limit darmowego klucza Gemini.
- Na darmowym planie Gemini Google może używać treści zapytań do ulepszania swoich usług – nie wpisywać w opisach map danych osobowych.

## Test lokalny

W folderze `proxy` utwórz plik `.dev.vars` z linią `GEMINI_API_KEY=...` (plik jest w `.gitignore`), uruchom `npx wrangler dev`
i wpisz w `DefaultProxyUrl` adres `http://127.0.0.1:8787/map`.
