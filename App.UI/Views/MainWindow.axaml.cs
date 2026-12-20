using App.Audio;
using App.Core;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace App.UI;

//Okno programu: trzyma wspólny dźwięk i mowę, pokazuje bieżący widok (menu albo gra) i przekazuje mu klawisze
public partial class MainWindow : Window
{
    private const string MapLoadErrorText = "Nie udało się wczytać mapy.";
    private const string ResumedText = "Wznowiono."; //potwierdzenie (w cichym miejscu mapy inaczej nic nie słychać)
    private const string SettingsResetText = "Przywrócono ustawienia domyślne.";
    private static readonly TimeSpan IntroDelay = TimeSpan.FromMilliseconds(300); //NVDA najpierw czyta tytuł okna

    private readonly AudioEngine _audioEngine = new AudioEngine(); //silnik dźwięku przestrzennego
    private readonly Speaker _speaker = new Speaker(); //komunikaty mowy
    private readonly GameSettings _settings; //ustawienia gracza (z pliku, wspólne dla wszystkich map)
    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NawigacjaAudio", "ustawienia.json");
    private readonly DispatcherTimer _introTimer; //opóźniona zapowiedź menu przy starcie

    private readonly HashSet<Key> _heldKeys = new HashSet<Key>(); //klawisze wciśnięte w tej chwili
    private readonly HashSet<Key> _ignoredKeys = new HashSet<Key>(); //wciśnięte przed zmianą widoku - pomijane aż do puszczenia

    private GameView? _gameView; //bieżąca gra (null w menu)
    private int _previewStepSoundId = -1; //krok do podglądu głośności (tylko w menu ustawień)
    private MenuView? _settingsView; //menu ustawień, gdy jest pokazane (wklejanie klucza jest asynchroniczne)

    private SoundCatalog? _soundCatalog; //katalog dźwięków: kreator i zasięgi dźwięków w grze (wczytany przy pierwszym użyciu)
    private Map? _createdMap; //mapa z kreatora czekająca na zapis albo odrzucenie
    private string _creatorDescription = string.Empty; //opis, z którego powstała (powrót do poprawek)

    public MainWindow()
    {
        InitializeComponent();

        _audioEngine.Initialize();
        _settings = SettingsStore.Load(_settingsPath);

        _introTimer = new DispatcherTimer { Interval = IntroDelay };
        _introTimer.Tick += (sender, e) =>
        {
            _introTimer.Stop();
            (Content as MenuView)?.Announce(includeHint: true);
        };

        ShowMainMenu(announce: false); //przy starcie zapowiada timer

        //zapowiedź dopiero po pokazaniu okna (inaczej NVDA utnie ją, czytając tytuł)
        Opened += (sender, e) => _introTimer.Start();

        //po Alt+Tab okno nie dostaje puszczenia klawiszy - gracz szedłby sam
        Deactivated += (sender, e) =>
        {
            _introTimer.Stop(); //bez zapowiedzi z nieaktywnego okna
            (Content as IScreen)?.ResetInput();
            _heldKeys.Clear();
            _ignoredKeys.Clear();
        };

        Closed += OnClosed;
    }

    //menu główne (wyjście z gry, jeśli trwała - jej dźwięki są zwalniane); select = pozycja wybrana na wejściu (np. powrót na "Ustawienia")
    private void ShowMainMenu(bool announce, MenuCommand? select = null, string? prefix = null)
    {
        _gameView?.Dispose();
        _gameView = null;

        VoiceMenu menu = VoiceMenu.CreateMainMenu();
        if (select is MenuCommand command)
            menu.SelectCommand(command);

        MenuView view = new MenuView(menu, _speaker, OnMenuSelected);
        ShowScreen(view);

        if (announce)
            view.Announce(includeHint: false, prefix);
    }

    //wybór mapy (z menu głównego); lista czytana z folderu przy każdym wejściu - nowa mapa widoczna bez restartu programu
    //Escape i "Powrót" wracają do menu głównego na pozycję "Wybierz mapę"
    private void ShowMapMenu()
    {
        List<MapEntry> maps = MapCatalog.Find(AssetPaths.MapsFolder, AssetPaths.UserMapsFolder); //najpierw wbudowane, potem z kreatora

        VoiceMenu menu = VoiceMenu.CreateMapMenu(maps);
        MenuView view = new MenuView(menu, _speaker, OnMenuSelected,
            onBack: () => ShowMainMenu(announce: true, select: MenuCommand.ChooseMap), helpText: HelpTexts.MapMenuHelp);
        ShowScreen(view);
        view.Announce(includeHint: false);
    }

    //menu ustawień (z menu głównego); Escape i "Powrót" zapisują ustawienia i wracają
    //select i prefix - przy ponownym pokazaniu po zmianie klucza API (pozycja i potwierdzenie)
    private void ShowSettingsMenu(MenuCommand? select = null, string? prefix = null)
    {
        //krok do podglądu głośności - gracz słyszy zmianę bez wchodzenia na mapę
        if (_previewStepSoundId < 0)
            _previewStepSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("krok.wav"), relativeToListener: true);

        VoiceMenu menu = VoiceMenu.CreateSettingsMenu(_settings, hasApiKey: ApiKeyStore.Load(AssetPaths.ApiKeyPath) != null);
        if (select is MenuCommand command)
            menu.SelectCommand(command);

        MenuView view = new MenuView(menu, _speaker, OnMenuSelected, onBack: LeaveSettings,
            helpText: HelpTexts.SettingsHelp, settings: _settings, onSettingChanged: PreviewSetting);
        ShowScreen(view);
        _settingsView = view;
        view.Announce(includeHint: prefix == null, prefix);
    }

    //Enter na "Klucz API": klucz ze schowka (nigdy nie czytany na głos)
    private async Task PasteApiKeyAsync()
    {
        string? text = null;
        try
        {
            IClipboard? clipboard = Clipboard;
            if (clipboard != null)
                text = await clipboard.TryGetTextAsync();
        }
        catch (Exception ex)
        {
            //np. schowek zajęty przez inny program
            Debug.WriteLine($"Schowek: {ex.Message}");
        }

        text = text?.Trim();
        if (!ApiKeyStore.IsValid(text))
        {
            _speaker.Speak(CreatorTexts.ApiKeyInvalid);
            return;
        }

        if (!ApiKeyStore.Save(AssetPaths.ApiKeyPath, text!))
        {
            _speaker.Speak(CreatorTexts.ApiKeySaveFailed);
            return;
        }

        if (Content == _settingsView) //gracz mógł w międzyczasie wyjść z ustawień
            ShowSettingsMenu(select: MenuCommand.ApiKey, prefix: CreatorTexts.ApiKeySaved);
        else
            _speaker.Speak(CreatorTexts.ApiKeySaved);
    }

    private void DeleteApiKey()
    {
        if (!ApiKeyStore.Delete(AssetPaths.ApiKeyPath))
        {
            _speaker.Speak(CreatorTexts.ApiKeySaveFailed);
            return;
        }

        ShowSettingsMenu(select: MenuCommand.ApiKey, prefix: CreatorTexts.ApiKeyDeleted);
    }

    //kreator map (z menu głównego); bez połączenia z LLM (brak serwera i klucza) albo katalogu dźwięków zostajemy w menu - opis nie przepadnie
    private void ShowCreator(string description = "", bool returning = false)
    {
        if (CreateLlmClient() == null)
        {
            _speaker.Speak(CreatorTexts.NoApiKey);
            return;
        }

        SoundCatalog? catalog = LoadSoundCatalog();
        if (catalog == null)
        {
            _speaker.Speak(CreatorTexts.NoCatalog);
            return;
        }

        CreatorView view = new CreatorView(_speaker, catalog, CreateLlmClient, OnMapCreated,
            onBack: () => ShowMainMenu(announce: true, select: MenuCommand.Creator), description, returning);
        ShowScreen(view);
    }

    //katalog dźwięków (kreator i zasięgi w grze); wczytany raz, przy błędzie null (gra działa z zasięgiem domyślnym)
    private SoundCatalog? LoadSoundCatalog()
    {
        if (_soundCatalog == null && !SoundCatalog.TryLoad(AssetPaths.SoundCatalogPath, out _soundCatalog, out string? error))
            Debug.WriteLine($"Katalog dźwięków: {error}");

        return _soundCatalog;
    }

    //klient LLM: własny klucz gracza ma pierwszeństwo, inaczej serwer pośredniczący programu; null = ani jednego, ani drugiego
    private static IMapLlmClient? CreateLlmClient()
    {
        string? key = ApiKeyStore.Load(AssetPaths.ApiKeyPath);
        if (key != null)
            return new GeminiMapClient(key);

        return string.IsNullOrWhiteSpace(GeminiMapClient.DefaultProxyUrl) ? null : GeminiMapClient.ForProxy(GeminiMapClient.DefaultProxyUrl);
    }

    //kreator skończył: podsumowanie i wybór, co dalej
    private void OnMapCreated(Map map, string description)
    {
        _createdMap = map;
        _creatorDescription = description;
        ShowCreatorResultMenu();
    }

    private void ShowCreatorResultMenu()
    {
        if (_createdMap == null)
            return;

        VoiceMenu menu = VoiceMenu.CreateCreatorResultMenu(MapSummary.Describe(_createdMap));
        MenuView view = new MenuView(menu, _speaker, OnMenuSelected,
            onBack: () => ShowCreator(_creatorDescription, returning: true), helpText: HelpTexts.CreatorResultHelp);
        ShowScreen(view);
        view.Announce(includeHint: false);
    }

    //zapis mapy z kreatora do folderu gracza; play = od razu gra
    private void SaveCreatedMap(bool play)
    {
        if (_createdMap == null)
            return;

        string path;
        try
        {
            path = MapSaver.Save(_createdMap, AssetPaths.UserMapsFolder);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Debug.WriteLine($"Zapis mapy: {ex.Message}");
            _speaker.Speak(CreatorTexts.SaveFailed);
            return;
        }

        _createdMap = null;
        _creatorDescription = string.Empty;

        if (play && StartGame(path))
            return;

        ShowMainMenu(announce: true, select: MenuCommand.ChooseMap, prefix: CreatorTexts.Saved);
    }

    private void DiscardCreatedMap()
    {
        _createdMap = null;
        _creatorDescription = string.Empty;
        ShowMainMenu(announce: true, select: MenuCommand.Creator, prefix: CreatorTexts.Discarded);
    }

    //zapis ustawień i powrót do menu głównego na pozycję "Ustawienia"
    private void LeaveSettings()
    {
        SettingsStore.Save(_settingsPath, _settings);

        _audioEngine.RemoveSound(_previewStepSoundId);
        _previewStepSoundId = -1;
        _settingsView = null;

        ShowMainMenu(announce: true, select: MenuCommand.Settings);
    }

    //podgląd zmiany: przy głośności kroków jeden krok z nową głośnością
    private void PreviewSetting(SettingKind kind)
    {
        if (kind != SettingKind.StepVolume || _settings.StepVolume <= 0)
            return;

        _audioEngine.SetSourceVolume(_previewStepSoundId, (float)_settings.StepVolume);
        _audioEngine.ReplaySound(_previewStepSoundId);
    }

    //Escape w grze: gra wstrzymana, menu pauzy (po celu bez "Wznów" i bez powrotu Escape)
    private void ShowPauseMenu()
    {
        if (_gameView == null)
            return;

        _gameView.Pause();

        bool canResume = !_gameView.IsGoalReached;
        VoiceMenu menu = VoiceMenu.CreatePauseMenu(canResume);
        MenuView view = new MenuView(menu, _speaker, OnMenuSelected, canResume ? ResumeGame : null);
        ShowScreen(view);
        view.Announce(includeHint: false);
    }

    //powrót z pauzy do gry
    private void ResumeGame()
    {
        if (_gameView == null)
            return;

        ShowScreen(_gameView);
        _gameView.Resume();
        _speaker.Speak(ResumedText);
    }

    //"Od nowa" z menu pauzy
    private void RestartGame()
    {
        if (_gameView == null)
            return;

        ShowScreen(_gameView); //najpierw widok (trzymany Enter trafi do ignorowanych), potem restart
        _gameView.Restart();
    }

    //zmiana widoku; klawisze trzymane w tej chwili nie trafią do nowego widoku (np. Enter z menu)
    private void ShowScreen(Control screen)
    {
        _introTimer.Stop();
        (Content as IScreen)?.ResetInput();
        if (Content is CreatorView creator && creator != screen)
            creator.Dispose(); //przerwanie tworzenia mapy, jeśli trwało
        _ignoredKeys.UnionWith(_heldKeys);
        Content = screen;
    }

    //zatwierdzona pozycja menu
    private void OnMenuSelected(VoiceMenuItem item)
    {
        switch (item.Command)
        {
            case MenuCommand.StartMap:
                if (item.MapPath != null)
                    StartGame(item.MapPath);
                break;

            case MenuCommand.Quit:
                Close();
                break;

            case MenuCommand.Resume:
                ResumeGame();
                break;

            case MenuCommand.Restart:
                RestartGame();
                break;

            case MenuCommand.MainMenu:
                ShowMainMenu(announce: true);
                break;

            case MenuCommand.ChooseMap:
                ShowMapMenu();
                break;

            case MenuCommand.Settings:
                ShowSettingsMenu();
                break;

            case MenuCommand.Creator:
                ShowCreator();
                break;

            case MenuCommand.ApiKey:
                _ = PasteApiKeyAsync();
                break;

            case MenuCommand.DeleteApiKey:
                DeleteApiKey();
                break;

            case MenuCommand.SaveAndPlay:
                SaveCreatedMap(play: true);
                break;

            case MenuCommand.SaveMap:
                SaveCreatedMap(play: false);
                break;

            case MenuCommand.RepeatSummary:
                (Content as MenuView)?.Announce(includeHint: false);
                break;

            case MenuCommand.DiscardMap:
                DiscardCreatedMap();
                break;

            case MenuCommand.ResetSettings:
                _settings.ResetToDefaults();
                SettingsStore.Save(_settingsPath, _settings);
                (Content as MenuView)?.RefreshSettings();
                _speaker.Speak(SettingsResetText);
                break;
        }
    }

    //wczytanie mapy i pokazanie gry; przy błędzie zostajemy w bieżącym menu (false)
    private bool StartGame(string mapPath)
    {
        _introTimer.Stop(); //spóźniona zapowiedź menu ucięłaby komunikat o błędzie

        if (!MapLoader.TryLoad(mapPath, out Map? map, out string? error))
        {
            Debug.WriteLine(error);
            _speaker.Speak(MapLoadErrorText);
            return false;
        }

        GameView game;
        try
        {
            game = new GameView(_audioEngine, _speaker, map, _settings, LoadSoundCatalog());
        }
        catch (Exception ex)
        {
            //np. uszkodzony plik WAV (GameView sam zwolnił to, co zdążył wczytać)
            Debug.WriteLine(ex);
            _speaker.Speak(MapLoadErrorText);
            return false;
        }

        _gameView?.Dispose();
        _gameView = game;
        ShowScreen(game);
        return true;
    }

    //zwolnienie dźwięków i mowy przy zamykaniu programu
    private void OnClosed(object? sender, EventArgs e)
    {
        _introTimer.Stop();
        (Content as CreatorView)?.Dispose(); //przerwanie tworzenia mapy
        SettingsStore.Save(_settingsPath, _settings); //np. zamknięcie okna w trakcie zmiany ustawień
        _gameView?.Dispose();
        _speaker.Dispose();
        _audioEngine.Dispose();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        _introTimer.Stop(); //gracz już działa - spóźniona zapowiedź by mu przerwała
        _heldKeys.Add(e.Key);

        if (_ignoredKeys.Contains(e.Key))
        {
            e.Handled = true;
            return;
        }

        //Ctrl - ucisza mowę (odruch użytkowników czytników ekranu); nie w polu tekstowym: skróty edycji
        //i prawy Alt przy polskich literach (Windows wysyła go jako Ctrl+Alt)
        if ((e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl) && (Content as IScreen)?.AllowsTextInput != true)
        {
            _speaker.Stop();
            return;
        }

        //Escape w grze - pauza (po sprawdzeniu ignorowanych: trzymany Escape przy powrocie z pauzy nie otworzy jej znowu)
        if (e.Key == Key.Escape && _gameView != null && Content == _gameView)
        {
            e.Handled = true;
            ShowPauseMenu();
            return;
        }

        (Content as IScreen)?.HandleKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        _heldKeys.Remove(e.Key);

        if (_ignoredKeys.Remove(e.Key))
            return;

        (Content as IScreen)?.HandleKeyUp(e);
    }
}
