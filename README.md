# Nawigacja Audio

Program do ćwiczenia orientacji przestrzennej wyłącznie słuchem, przygotowany z myślą o osobach niewidomych. Gracz chodzi po mapie, a dźwięk przestrzenny w słuchawkach mówi mu, gdzie są punkty orientacyjne, ściany, drzwi i cel. Mapy można tworzyć z opisu słownego dzięki kreatorowi korzystającemu ze sztucznej inteligencji.

Program powstał w ramach pracy inżynierskiej „Projekt i implementacja aplikacji do tworzenia dźwiękowych scen 3D dla potrzeb wspomagania nauki orientacji przestrzennej osób niewidomych” (Uniwersytet w Siedlcach).

## Wymagania

- Windows 10 lub Windows 11, 64-bitowy.
- Słuchawki stereo. Na głośnikach kierunek dźwięku jest nieczytelny.
- W ustawieniach Windows musi być wyłączony dźwięk mono (Ustawienia, Ułatwienia dostępu, Dźwięk). Przy włączonym dźwięku mono nie słychać, co jest po lewej, a co po prawej.
- Czytnik ekranu NVDA nie jest wymagany. Gdy NVDA działa, program mówi jego głosem. Bez NVDA mówi głosem systemu Windows; na Windows w innym języku niż polski trzeba doinstalować polski głos (pakiet mowy).
- Internet jest potrzebny tylko do kreatora map.

## Pobranie i uruchomienie

1. Na stronie repozytorium otwórz [zakładkę Releases](../../releases) i pobierz plik zip z najnowszej wersji.
2. Rozpakuj całe archiwum do zwykłego folderu, na przykład na pulpit. Nie uruchamiaj programu bezpośrednio z wnętrza pliku zip.
3. Uruchom plik NawigacjaAudio.exe.

Nie trzeba niczego instalować, program zawiera wszystko, czego potrzebuje, także środowisko .NET.

Przy pierwszym uruchomieniu Windows może pokazać okno „System Windows ochronił ten komputer”, ponieważ program nie ma podpisu cyfrowego. Należy wybrać „Więcej informacji”, a potem przycisk „Uruchom mimo to”.

## Pierwsze kroki

Po uruchomieniu program sam zapowiada menu główne. Wszystkie menu są mówione: program czyta zaznaczoną pozycję i jej numer na liście. Klawisz F1 w każdym miejscu programu czyta pomoc dla tego miejsca.

Na czas gry warto wyłączyć w NVDA czytanie wpisywanych znaków skrótem NVDA+2. Inaczej NVDA odczytuje litery klawiszy ruchu i zagłusza dźwięki gry. Tym samym skrótem włącza się je z powrotem, na przykład przed pisaniem opisu w kreatorze map.

Na początek polecana jest mapa Samouczek.

## Klawisze

### W menu

- Strzałka w górę i w dół: wybór pozycji.
- Home i End: pierwsza i ostatnia pozycja.
- Enter: zatwierdzenie.
- Escape: powrót.
- Strzałka w lewo i w prawo: zmiana wartości w Ustawieniach.
- F1: pomoc.
- Ctrl: uciszenie mowy.

### W grze

Klawisze ruchu i obrotu należy przytrzymywać, a nie naciskać pojedynczo. Ruch jest płynny i trwa tak długo, jak trzymany jest klawisz.

- W i S: ruch do przodu i do tyłu.
- A i D: krok w lewo i w prawo, bez obrotu.
- Q i E: obrót w lewo i w prawo.
- Spacja: otwarcie lub zamknięcie drzwi przed graczem.
- C: gdzie jest cel, czyli jego nazwa, odległość i kierunek według tarczy zegara.
- V: opis otoczenia, czyli nazwa miejsca, najbliższe przeszkody z przodu, z prawej, z tyłu i z lewej oraz najbliższe punkty dźwiękowe.
- Escape: pauza z wyborem: wznów, rozpocznij od początku albo wróć do menu głównego.
- R: rozpoczęcie mapy od nowa, po dojściu do celu.
- F1: pomoc.
- Ctrl: uciszenie mowy.

Wejście w ścianę zatrzymuje gracza i daje dźwięk uderzenia. Program nigdy nie przesuwa gracza bez jego woli, na przykład nie ślizga go wzdłuż ściany. Dźwięki słychać przez ściany ciszej. Dźwięk zza rogu dochodzi z kierunku tego rogu, a dźwięk zza zamkniętych drzwi z kierunku drzwi.

## Mapy

W menu „Wybierz mapę” są trzy mapy wbudowane, a po nich mapy zapisane z kreatora.

- Samouczek: dwa pomieszczenia, przedpokój i pokój, połączone zamkniętymi drzwiami. Celem jest tykający zegar w pokoju.
- Ulica: chodnik, jezdnia z przejściem dla pieszych i sygnalizatorem oraz park za płotem z wejściem na wprost przejścia. Samochody jadą tylko wtedy, gdy pieszy ma czerwone światło: sygnalizator piszczy wtedy wolno, a przy zielonym szybko. Celem jest cicha ławka w parku. Kierunek do niej podaje klawisz C.
- Prezentacja: Slalom i Okluzja: duża hala z drzwiami, płotem i wentylatorem, a na zewnątrz pieszy i samochód. Celem jest zegar w hali.

## Kreator map

Kreator tworzy mapę ze słownego opisu. Mapę układa sztuczna inteligencja Gemini firmy Google, a program sprawdza ją przed pokazaniem: czy da się dojść do celu i do każdego miejsca oraz czy nic nie stoi w przejściach. Jeśli coś się nie zgadza, program sam prosi o poprawkę, najwyżej trzy razy.

1. W menu głównym wybierz „Kreator map”. Program przeniesie do pola „Opis mapy”.
2. Wpisz opis miejsca, na przykład: „Mieszkanie z przedpokojem, kuchnią i łazienką. W kuchni gra radio. Celem jest łazienka.”. Można opisać pomieszczenia, drzwi, dźwięki, ruchome źródła dźwięku i cel. Można też napisać „mapa bez celu”, żeby swobodnie zwiedzać.
3. Naciśnij Enter, żeby utworzyć mapę. Trwa to zwykle od 10 do 30 sekund. Gdy trwa dłużej, program co jakiś czas mówi, że nadal tworzy mapę. Escape przerywa tworzenie.
4. Program czyta krótkie podsumowanie mapy i pokazuje menu: „Zapisz i zagraj”, „Zapisz”, „Powtórz podsumowanie”, „Wróć do opisu” i „Odrzuć”.

W polu opisu klawisz F2 czyta wpisany opis, F1 czyta pomoc, a Escape wraca do menu głównego. Po wyborze „Wróć do opisu” wcześniejszy opis zostaje w polu i można go poprawić.

### Połączenie z Gemini i prywatność

Kreator nie wymaga żadnej konfiguracji: łączy się z Gemini przez serwer pośredniczący programu. Serwer ma limity liczby zapytań, więc może być chwilowo zajęty; wtedy wystarczy spróbować za minutę. Po zakończeniu pracy dyplomowej serwer może zostać wyłączony.

Zamiast serwera programu można używać własnego klucza do Gemini z Google AI Studio. Klucz trzeba skopiować do schowka, a potem w Ustawieniach nacisnąć Enter na pozycji „Własny klucz API”. Klucz jest zapisywany na komputerze w zwykłym pliku tekstowym, bez szyfrowania. Pozycja „Usuń własny klucz API” go usuwa.

Program korzysta z bezpłatnego planu Gemini. W tym planie Google może wykorzystywać treść zapytań do ulepszania swoich usług. Dlatego w opisie mapy nie należy wpisywać danych osobowych ani prawdziwych adresów.

## Ustawienia i pliki

W Ustawieniach można zmienić prędkość chodu, długość kroku, czyli odległość między dźwiękami kroków, oraz głośność kroków. Zmiany zapisują się same. Pozycja „Przywróć domyślne” przywraca wartości początkowe.

Program zapisuje swoje pliki w folderze %APPDATA%\NawigacjaAudio. Ten adres można wpisać w pasku adresu Eksploratora plików albo w oknie Uruchom (Windows+R).

- ustawienia.json: ustawienia.
- Mapy: mapy zapisane z kreatora. Niepotrzebne mapy można stąd usunąć, a inne mapy można tu skopiować.
- klucz-api.txt: własny klucz API, jeśli został wpisany.

## Budowanie ze źródeł

Potrzebny jest .NET 10 SDK. Rozwiązanie NawigacjaAudio.slnx można otworzyć w Visual Studio 2026 albo zbudować poleceniem dotnet build. Program uruchamia projekt App.UI.

Projekty:

- App.Core: logika bez dźwięku i interfejsu, czyli mapy, ruch, rozchodzenie się dźwięku, opisy mowy, menu i kreator map.
- App.Audio: odtwarzanie dźwięku przestrzennego przez OpenAL Soft.
- App.UI: okno programu (Avalonia), mowa (NVDA i głos Windows) oraz połączenie z Gemini.
- Folder proxy: serwer pośredniczący kreatora map na Cloudflare Workers. Wdrożenie opisuje plik README.md w tym folderze.

## Licencje i źródła

Program korzysta z bibliotek:

- [Avalonia UI](https://avaloniaui.net), licencja MIT.
- [OpenTK](https://opentk.net), licencja MIT.
- [OpenAL Soft](https://openal-soft.org), licencja LGPL. Dołączony plik openal32.dll.
- [NVDA Controller Client](https://github.com/nvaccess/nvda) firmy NV Access, licencja LGPL 2.1. Dołączony plik nvdaControllerClient.dll, tekst licencji w pliku nvdaControllerClient-licencja.txt.

Nagrania dźwięków pochodzą z serwisu Pixabay (Pixabay Content License) i zostały przycięte, zmiksowane do mono i wyrównane głośnościowo. Kilka dźwięków jest syntetycznych. Pełne zestawienie: [plik ze źródłami dźwięków](ZRODLA_DZWIEKOW.md).
