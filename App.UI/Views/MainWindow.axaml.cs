using App.Audio;
using App.Core;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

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
    private void ShowMainMenu(bool announce, MenuCommand? select = null)
    {
        _gameView?.Dispose();
        _gameView = null;

        VoiceMenu menu = VoiceMenu.CreateMainMenu();
        if (select is MenuCommand command)
            menu.SelectCommand(command);

        MenuView view = new MenuView(menu, _speaker, OnMenuSelected);
        ShowScreen(view);

        if (announce)
            view.Announce(includeHint: false);
    }

    //wybór mapy (z menu głównego); lista czytana z folderu przy każdym wejściu - nowa mapa widoczna bez restartu programu
    //Escape i "Powrót" wracają do menu głównego na pozycję "Wybierz mapę"
    private void ShowMapMenu()
    {
        List<MapEntry> maps = MapCatalog.Find(AssetPaths.MapsFolder);

        VoiceMenu menu = VoiceMenu.CreateMapMenu(maps);
        MenuView view = new MenuView(menu, _speaker, OnMenuSelected,
            onBack: () => ShowMainMenu(announce: true, select: MenuCommand.ChooseMap), helpText: HelpTexts.MapMenuHelp);
        ShowScreen(view);
        view.Announce(includeHint: false);
    }

    //menu ustawień (z menu głównego); Escape i "Powrót" zapisują ustawienia i wracają
    private void ShowSettingsMenu()
    {
        //krok do podglądu głośności - gracz słyszy zmianę bez wchodzenia na mapę
        _previewStepSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("krok.wav"), relativeToListener: true);

        VoiceMenu menu = VoiceMenu.CreateSettingsMenu(_settings);
        MenuView view = new MenuView(menu, _speaker, OnMenuSelected, onBack: LeaveSettings,
            helpText: HelpTexts.SettingsHelp, settings: _settings, onSettingChanged: PreviewSetting);
        ShowScreen(view);
        view.Announce(includeHint: true);
    }

    //zapis ustawień i powrót do menu głównego na pozycję "Ustawienia"
    private void LeaveSettings()
    {
        SettingsStore.Save(_settingsPath, _settings);

        _audioEngine.RemoveSound(_previewStepSoundId);
        _previewStepSoundId = -1;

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

            case MenuCommand.ResetSettings:
                _settings.ResetToDefaults();
                SettingsStore.Save(_settingsPath, _settings);
                (Content as MenuView)?.RefreshSettings();
                _speaker.Speak(SettingsResetText);
                break;
        }
    }

    //wczytanie mapy i pokazanie gry; przy błędzie zostajemy w wyborze mapy
    private void StartGame(string mapPath)
    {
        _introTimer.Stop(); //spóźniona zapowiedź menu ucięłaby komunikat o błędzie

        if (!MapLoader.TryLoad(mapPath, out Map? map, out string? error))
        {
            Debug.WriteLine(error);
            _speaker.Speak(MapLoadErrorText);
            return;
        }

        GameView game;
        try
        {
            game = new GameView(_audioEngine, _speaker, map, _settings);
        }
        catch (Exception ex)
        {
            //np. uszkodzony plik WAV (GameView sam zwolnił to, co zdążył wczytać)
            Debug.WriteLine(ex);
            _speaker.Speak(MapLoadErrorText);
            return;
        }

        _gameView?.Dispose();
        _gameView = game;
        ShowScreen(game);
    }

    //zwolnienie dźwięków i mowy przy zamykaniu programu
    private void OnClosed(object? sender, EventArgs e)
    {
        _introTimer.Stop();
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

        //Ctrl - ucisza mowę w każdym widoku (odruch użytkowników czytników ekranu)
        if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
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
