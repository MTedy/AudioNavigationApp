using App.Audio;
using App.Core;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace App.UI;

//Widok gry: radar, dźwięki i sterowanie na jednej mapie
public partial class GameView : UserControl, IScreen, IDisposable
{
    private readonly AudioEngine _audioEngine; //silnik dźwięku przestrzennego
    private readonly Speaker _speaker; //komunikaty mowy (wspólne z oknem)
    private readonly SoundCatalog? _soundCatalog; //zasięgi dźwięków (null = katalog nie wczytał się - zasięg domyślny)
    private readonly DispatcherTimer _gameLoop;
    private readonly Stopwatch _frameTimer = new Stopwatch();

    private readonly GameWorld _world; //świat gry (mapa + gracz)

    //stany klawiszy
    private bool _isWPressed, _isSPressed, _isAPressed, _isDPressed; //Poruszanie WSAD
    private bool _isQPressed, _isEPressed; //Obrót QE
    private bool _isSpacePressed; //Klawisz akcji
    private bool _isCPressed; //Klawisz opisu celu
    private bool _isVPressed; //Klawisz opisu otoczenia
    private bool _isF1Pressed; //Klawisz pomocy

    private int _bumpSoundId = -1; //ID dźwięku odtwarzanego przy kontakcie ze ścianą
    private int _successSoundId = -1; //ID dźwięku odtwarzanego po dojściu do celu
    private int _doorOpenSoundId = -1; //ID dźwięku otwierania drzwi
    private int _doorCloseSoundId = -1; //ID dźwięku zamykania drzwi
    private int _stepSoundId = -1; //ID dźwięku kroku

    private readonly List<LandmarkSound> _landmarkSounds = new List<LandmarkSound>(); //zapętlone dźwięki punktów orientacyjnych
    private readonly Dictionary<Wall, Line> _wallLines = new Dictionary<Wall, Line>();
    private readonly List<AmbientSound> _ambientSounds = new List<AmbientSound>(); //tła stref
    private readonly List<MovingSound> _movingSounds = new List<MovingSound>(); //dźwięki ruchomych źródeł
    private readonly Dictionary<MovingSourceState, Ellipse> _movingDots = new Dictionary<MovingSourceState, Ellipse>(); //kropki ruchomych źródeł na radarze

    private const double PixelsPerMeter = 20.0; //Skla 1m = 20px
    private const double BumpSoundDistance = 1.0; //odległość dźwięku uderzenia od gracza w kierunku ruchu
    private const double AmbientGain = 0.25; //głosność tła strefy
    private const double AmbientFadeTime = 0.25; //s - tempo przenikania teł
    

    public GameView(AudioEngine audioEngine, Speaker speaker, Map map, GameSettings settings, SoundCatalog? soundCatalog)
    {
        InitializeComponent();

        _audioEngine = audioEngine;
        _speaker = speaker;
        _soundCatalog = soundCatalog;
        _world = new GameWorld(map, settings);

        //pętla gry (tworzona przed dźwiękami, żeby Dispose działał też przy błędzie wczytywania)
        _gameLoop = new DispatcherTimer();
        _gameLoop.Interval = TimeSpan.FromMilliseconds(16);
        _gameLoop.Tick += GameLoop_Tick;

        try
        {
            _bumpSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("bump.wav"));
            _successSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("sukces.wav"), relativeToListener: true);
            _doorOpenSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("drzwi_otwarcie.wav"));
            _doorCloseSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("drzwi_zamkniecie.wav"));

            //krok pod nogami gracza (względem słuchacza)
            _stepSoundId = _audioEngine.LoadOneShotSound(AssetPaths.GetSoundPath("krok.wav"), relativeToListener: true);
            _audioEngine.SetSourceVolume(_stepSoundId, (float)_world.Settings.StepVolume);

            LoadMap(map);
        }
        catch
        {
            //np. uszkodzony plik WAV - zwolnienie tego, co zdążyło się wczytać, i błąd dalej do okna
            Dispose();
            throw;
        }

        _frameTimer.Start();
        _gameLoop.Start();

        //radar wyśrodkowany na graczu, gdy widok dostanie rozmiar (i po zmianie rozmiaru okna)
        SizeChanged += (sender, e) => UpdatePlayerUI();

        UpdatePlayerUI();

        //nazwa mapy, strefa startowa i podpowiedź F1
        _speaker.Speak(EnvironmentDescriber.DescribeStart(_world));
    }

    //radar i dźwięki mapy (mapa sprawdzona wcześniej przez MapLoader)
    private void LoadMap(Map map)
    {
        //Strefy: rysowanie pod resztą radaru i dźwięki tła
        int zoneDrawIndex = 0;
        for (int i = map.Zones.Count - 1; i >= 0; i--)
        {
            MapZone zone = map.Zones[i];

            foreach (var area in zone.Areas)
            {
                Rectangle zoneRect = new Rectangle
                {
                    Width = area.Width * PixelsPerMeter,
                    Height = area.Height * PixelsPerMeter,
                    Stroke = Brushes.SteelBlue,
                    StrokeThickness = 1,
                    Fill = new SolidColorBrush(Colors.SteelBlue, 0.12)
                };

                Canvas.SetLeft(zoneRect, area.X * PixelsPerMeter);
                Canvas.SetTop(zoneRect, area.Y * PixelsPerMeter);
                MainCanvas.Children.Insert(zoneDrawIndex++, zoneRect);
            }

            //nazwa strefy przy pierwszym prostokącie (ukryta przed czytnikiem ekranu)
            TextBlock zoneLabel = new TextBlock
            {
                Text = zone.Name,
                Foreground = Brushes.SteelBlue,
                FontSize = 12,
                IsHitTestVisible = false
            };
            AutomationProperties.SetAccessibilityView(zoneLabel, AccessibilityView.Raw);

            Canvas.SetLeft(zoneLabel, zone.Areas[0].X * PixelsPerMeter + 4);
            Canvas.SetTop(zoneLabel, zone.Areas[0].Y * PixelsPerMeter + 2);
            MainCanvas.Children.Insert(zoneDrawIndex++, zoneLabel);

            //jedno źródło na plik tła
            if (!string.IsNullOrWhiteSpace(zone.AmbientFile) && FindAmbient(zone.AmbientFile) == null)
            {
                int ambientId = _audioEngine.AddAmbientSource(AssetPaths.GetSoundPath(zone.AmbientFile));
                _ambientSounds.Add(new AmbientSound(zone.AmbientFile, ambientId));
            }
        }

        //rysowanie celu
        if (map.Goal != null)
        {
            double radiusPx = map.Goal.Radius * PixelsPerMeter;

            Ellipse goalZone = new Ellipse
            {
                Width = radiusPx * 2,
                Height = radiusPx * 2,
                Stroke = Brushes.Gold,
                StrokeThickness = 2
            };

            Canvas.SetLeft(goalZone, map.Goal.X * PixelsPerMeter - radiusPx);
            Canvas.SetTop(goalZone, map.Goal.Y * PixelsPerMeter - radiusPx);
            MainCanvas.Children.Add(goalZone);

            Ellipse goalDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Brushes.Gold
            };

            Canvas.SetLeft(goalDot, map.Goal.X * PixelsPerMeter - 3);
            Canvas.SetTop(goalDot, map.Goal.Y * PixelsPerMeter - 3);
            MainCanvas.Children.Add(goalDot);
        }

        //Rysowanie punktów dźwiękowych
        foreach (var landmark  in map.Landmarks)
        {
            Ellipse dot = new Ellipse
            {
                Width = 16,
                Height = 16,
                Fill = Brushes.LimeGreen
            };

            //ustawienie kropki
            Canvas.SetLeft(dot, landmark.X * PixelsPerMeter - 8);
            Canvas.SetTop(dot, landmark.Y * PixelsPerMeter - 8);

            MainCanvas.Children.Add(dot);

            double rolloff = RolloffFor(landmark.AudioFile, landmark.Range);
            int sourceId = _audioEngine.AddLoopingSoundSource(AssetPaths.GetSoundPath(landmark.AudioFile), landmark.X, landmark.Y,
                rolloffFactor: (float)rolloff);
            _landmarkSounds.Add(new LandmarkSound(landmark, sourceId, rolloff));
        }

        //Ruchome źródła: trasa (przerywana linia), kropka i dźwięk
        foreach (var moving in _world.MovingSources)
        {
            MovingSource source = moving.Source;

            var routePoints = new List<Avalonia.Point>();
            foreach (var point in source.Waypoints)
                routePoints.Add(new Avalonia.Point(point.X * PixelsPerMeter, point.Y * PixelsPerMeter));

            //Loop - trasa zamknięta
            if (source.Mode == MovementMode.Loop)
                routePoints.Add(routePoints[0]);

            Polyline route = new Polyline
            {
                Points = routePoints,
                Stroke = Brushes.Plum,
                StrokeThickness = 1,
                StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 4 }
            };
            MainCanvas.Children.Add(route);

            Ellipse dot = new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = Brushes.Plum
            };
            MainCanvas.Children.Add(dot);
            _movingDots[moving] = dot;

            double rolloff = RolloffFor(source.AudioFile, source.Range);
            int sourceId = _audioEngine.AddLoopingSoundSource(AssetPaths.GetSoundPath(source.AudioFile), moving.Position.X, moving.Position.Y,
                rolloffFactor: (float)rolloff);
            _movingSounds.Add(new MovingSound(moving, sourceId, rolloff));
        }
        UpdateMovingDots();

        //Rysowanie ścian
        foreach (var wall in  map.Walls)
        {
            Line wallLine = new Line
            {
                StartPoint = new Avalonia.Point(wall.StartX * PixelsPerMeter, wall.StartY * PixelsPerMeter),
                EndPoint = new Avalonia.Point(wall.EndX * PixelsPerMeter, wall.EndY * PixelsPerMeter),
                Stroke = GetWallBrush(wall),
                StrokeThickness = 4
            };

            MainCanvas.Children.Add(wallLine);
            _wallLines[wall] = wallLine;
        }
        UpdateSoundSources(0, snap: true);
        PlayLoopingSounds();        
    }

    //Tło o podanym pliku
    private AmbientSound? FindAmbient(string audioFile)
    {
        foreach (var ambient in _ambientSounds)
        {
            if (string.Equals(ambient.AudioFile, audioFile, StringComparison.OrdinalIgnoreCase))
                return ambient;
        }

        return null;
    }

    //Włączenie wszystkich petli (punkty orientacyjne i tła)
    private void PlayLoopingSounds()
    {
        foreach (var sound in _landmarkSounds)
            _audioEngine.PlaySound(sound.SourceId);

        foreach (var ambient in _ambientSounds)
            _audioEngine.PlaySound(ambient.SourceId);

        foreach (var sound in _movingSounds)
            _audioEngine.PlaySound(sound.SourceId);
    }

    //Zatrzymanie wszystkich pętli
    private void StopLoopingSounds()
    {
        foreach (var sound in _landmarkSounds)
            _audioEngine.StopSound(sound.SourceId);

        foreach (var ambient in _ambientSounds)
            _audioEngine.StopSound(ambient.SourceId);


        foreach (var sound in _movingSounds)
            _audioEngine.StopSound(sound.SourceId);
    }

    //Kropki ruchomych źródeł (w pauzie między przejazdami ukryte)
    private void UpdateMovingDots()
    {
        foreach (var (moving, dot) in _movingDots)
        {
            dot.IsVisible = moving.IsActive;
            Canvas.SetLeft(dot, moving.Position.X * PixelsPerMeter - 7);
            Canvas.SetTop(dot, moving.Position.Y * PixelsPerMeter - 7);
        }
    }

    private static IBrush GetWallBrush(Wall wall)
    {
        return wall.Type switch
        {
            WallType.Wall => Brushes.LightGray,
            WallType.Fence => Brushes.MediumSeaGreen,
            WallType.Door => wall.IsOpen ? Brushes.DimGray : Brushes.Orange,
            _ => Brushes.Yellow
        };
    }

    //Odświerzanie kolorów ścian na radarze
    private void RefreshWallColors()
    {
        foreach (var (wall, line) in _wallLines)
            line.Stroke = GetWallBrush(wall);
    }

    private void GameLoop_Tick(object?  sender, EventArgs e)
    {
        if (!_gameLoop.IsEnabled) return; //zaległy tick tuż po Pause

        double deltaTime = _frameTimer.Elapsed.TotalSeconds;
        _frameTimer.Restart();

        var input = new MovementInput(
            Forward: _isWPressed,
            Backward: _isSPressed,
            StrafeLeft: _isAPressed,
            StrafeRight: _isDPressed,
            TurnLeft: _isQPressed,
            TurnRight: _isEPressed);

        _world.Update(deltaTime, input);        

        Player player = _world.Player;

        //sluchacz najpierw, tak aby dżwieki grały względem nowej pozycji
        UpdateSoundSources(deltaTime, snap: false);

        //dźwięk w momencie uderzenia
        if (_world.JustBumped)
        {
            Point2D bumpPoint = player.Position + _world.BumpDirection * BumpSoundDistance;
            _audioEngine.PlaySoundAt(_bumpSoundId, bumpPoint.X, bumpPoint.Y);
        }

        //kolejny krok (co długość kroku faktycznie przebytej drogi)
        if (_world.JustStepped && _world.Settings.StepVolume > 0) //0 = kroki wyłączone
            _audioEngine.ReplaySound(_stepSoundId);

        //dojście do celu
        if (_world.JustReachedGoal)
        {
            StopLoopingSounds();
            _audioEngine.PlaySound(_successSoundId);
            _speaker.Speak(EnvironmentDescriber.GoalReachedText);
        }
        //wejście do innej strefy
        else if (_world.JustChangedZone)
        {
            string? zoneText = EnvironmentDescriber.DescribeZone(_world.CurrentZone);
            if (zoneText != null)
                _speaker.Speak(zoneText);
        } 

        UpdateTelemetry(); 
        UpdateMovingDots(); //źródła ruszają sie też, kiedy gracz stoi

        if (_isWPressed || _isSPressed || _isAPressed || _isDPressed || _isQPressed || _isEPressed)
        {
            UpdatePlayerUI();
        }      
    }

    //zasięg dźwięku: nadpisanie w mapie, inaczej z katalogu, inaczej domyślny (np. własny plik spoza katalogu)
    private double RolloffFor(string audioFile, SoundRange? range)
    {
        SoundRange resolved = range ?? _soundCatalog?.Find(audioFile)?.Range ?? SoundPropagation.DefaultRange;
        return SoundPropagation.RolloffFor(resolved);
    }

    //pozycja słuchacza oraz pozycja i głośność źródeł (okluzja i dyfrakcja)
    private void UpdateSoundSources(double deltaTime, bool snap)
    {
        Player player = _world.Player;

        _audioEngine.UpdateListener(player.X, player.Y, player.Rotation);

        foreach (var sound in _landmarkSounds)
        {
            SoundPath path = SoundPropagation.Compute(player.Position, sound.Landmark.Position, _world.Map.Walls, sound.Rolloff);

            sound.CurrentGain = snap
                ? path.Gain
                : SoundPropagation.SmoothGain(sound.CurrentGain, path.Gain, deltaTime);

            _audioEngine.SetSourceVolume(sound.SourceId, (float)sound.CurrentGain);
            _audioEngine.UpdateSourcePosition(sound.SourceId, path.VirtualPosition.X, path.VirtualPosition.Y);
        }

        foreach (var sound in _movingSounds)
        {
            MovingSourceState moving = sound.State;
            SoundPath path = SoundPropagation.Compute(player.Position, moving.Position, _world.Map.Walls, sound.Rolloff);

            sound.CurrentGain = snap
                ? path.Gain
                : SoundPropagation.SmoothGain(sound.CurrentGain, path.Gain, deltaTime);

            //obecność mnożona po wygładzeniu - na końcu przejazdu głośność jest dokładnie 0
            _audioEngine.SetSourceVolume(sound.SourceId, (float)(sound.CurrentGain * moving.Presence));
            _audioEngine.UpdateSourcePosition(sound.SourceId, path.VirtualPosition.X, path.VirtualPosition.Y);
        }

        //gra tylko tło bierzącej strefy, reszta płynnie cichnie
        string? currentAmbient = _world.CurrentZone?.AmbientFile;

        foreach (var ambient in _ambientSounds)
        {
            bool isActive = string.Equals(ambient.AudioFile, currentAmbient, StringComparison.OrdinalIgnoreCase);
            double target = isActive ? AmbientGain : 0.0;

            ambient.CurrentGain = snap
                ? target
                : SoundPropagation.SmoothGain(ambient.CurrentGain, target, deltaTime, AmbientFadeTime);

            _audioEngine.SetSourceVolume(ambient.SourceId, (float)ambient.CurrentGain);
        }
    }

    //telemetria dla widzącego opiekuna
    private void UpdateTelemetry()
    {
        if (_world.IsGoalReached)
        {
            TelemetryText.Text = "Cel osiągnięty! R - zagraj ponownie";
            return;
        }

        Player player = _world.Player;

        var telemetry = new StringBuilder();
        telemetry.AppendLine($"X: {player.X:F1} m | Y: {player.Y:F1} m | Kąt: {Math.Round(player.Rotation)}° | Ściany: {_world.Map.Walls.Count}");

        telemetry.AppendLine($"Strefa: {_world.CurrentZone?.Name ?? "-"}");

        if (_world.Goal != null)
        {
            double goalDistance = player.Position.DistanceTo(_world.Goal.Position);
            double goalAngle = player.RelativeAngleTo(_world.Goal.Position);

            telemetry.AppendLine($"CEL {_world.Goal.Name}: {goalDistance:F1} m, {Math.Round(goalAngle)}°");
        }

        foreach (var landmark in _world.Map.Landmarks)
        {
            double distance = player.Position.DistanceTo(landmark.Position);
            double angle = player.RelativeAngleTo(landmark.Position);

            telemetry.AppendLine($"{landmark.Name}: {distance:F1} m, {Math.Round(angle)}°");
        }

        foreach (var moving in _world.MovingSources)
        {
            if (!moving.IsActive)
            {
                telemetry.AppendLine($"{moving.Source.Name}: przerwa");
                continue;
            }

            double distance = player.Position.DistanceTo(moving.Position);
            double angle = player.RelativeAngleTo(moving.Position);

            telemetry.AppendLine($"{moving.Source.Name} (ruch): {distance:F1} m, {Math.Round(angle)}°");
        }

        TelemetryText.Text = telemetry.ToString();
    }

    //cel osiągnięty (okno pokazuje wtedy menu bez "Wznów")
    public bool IsGoalReached => _world.IsGoalReached;

    //pauza: świat stoi, pętle dźwięków wstrzymane (wznowią się od tego samego miejsca)
    public void Pause()
    {
        _gameLoop.Stop();
        _frameTimer.Stop();
        ResetInput();

        foreach (var sound in _landmarkSounds)
            _audioEngine.PauseSound(sound.SourceId);

        foreach (var ambient in _ambientSounds)
            _audioEngine.PauseSound(ambient.SourceId);

        foreach (var sound in _movingSounds)
            _audioEngine.PauseSound(sound.SourceId);

        StopOneShotSounds();
    }

    //powrót z pauzy (tylko przed osiągnięciem celu)
    public void Resume()
    {
        PlayLoopingSounds(); //PlaySound wznawia wstrzymane źródło

        _frameTimer.Restart(); //bez ogromnego dt za czas pauzy
        _gameLoop.Start();
    }

    //od nowa: klawisz R po celu albo "Od nowa" w pauzie
    public void Restart()
    {
        StopOneShotSounds();
        StopLoopingSounds(); //wstrzymane pętle startują od początku, a nie od miejsca pauzy

        _world.Reset();
        RefreshWallColors();
        UpdateMovingDots();

        //najpierw nowa pozycja i głośność źródeł, dopiero potem włączenie pętli
        UpdateSoundSources(0, snap: true);

        PlayLoopingSounds();

        UpdateTelemetry();
        UpdatePlayerUI();

        _frameTimer.Restart();
        _gameLoop.Start(); //w pauzie pętla stała

        _speaker.Speak(EnvironmentDescriber.DescribeStart(_world));
    }

    //zatrzymanie dźwięków jednorazowych (np. melodia sukcesu)
    private void StopOneShotSounds()
    {
        _audioEngine.StopSound(_bumpSoundId);
        _audioEngine.StopSound(_successSoundId);
        _audioEngine.StopSound(_doorOpenSoundId);
        _audioEngine.StopSound(_doorCloseSoundId);
        _audioEngine.StopSound(_stepSoundId);
    }

    //klawisze gry (Ctrl obsługuje okno)
    public void HandleKeyDown(KeyEventArgs e)
    {
        //R działa tylko po dojściu do celu (leży obok E, łatwo trafić przypadkiem)
        if (e.Key == Key.R && _world.IsGoalReached)
        {
            Restart();
            return;
        }

        //Spacja - akcja w momencie wciśnięcia
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            if (!_isSpacePressed && !_world.IsGoalReached)
                Interact();
        }

        //C - gdzie jest cel
        if (e.Key == Key.C)
        {
            e.Handled = true;
            if (!_isCPressed)
                _speaker.Speak(EnvironmentDescriber.DescribeGoal(_world));
        }

        //V - co jest wokół gracza
        if (e.Key == Key.V)
        {
            e.Handled = true;
            if (!_isVPressed)
                _speaker.Speak(EnvironmentDescriber.DescribeSurroundings(_world));
        }

        //F1 - lista klawiszy
        if (e.Key == Key.F1)
        {
            e.Handled = true;
            if (!_isF1Pressed)
                _speaker.Speak(HelpTexts.GameHelp);
        }

        UpdateKeyState(e.Key, true);
    }

    //Klawisz akcji: drzwi
    private void Interact()
    {
        InteractionResult result = _world.Interact();

        switch (result.Status)
        {
            case InteractionStatus.Opened:
                _audioEngine.PlaySoundAt(_doorOpenSoundId, result.Point.X, result.Point.Y);
                RefreshWallColors();
                break;

            case InteractionStatus.Closed:
                _audioEngine.PlaySoundAt(_doorCloseSoundId, result.Point.X, result.Point.Y);
                RefreshWallColors();
                break;

            case InteractionStatus.Blocked:
                _speaker.Speak(EnvironmentDescriber.DoorBlockedText);
                break;

            case InteractionStatus.None:
                _speaker.Speak(EnvironmentDescriber.NothingToInteractText);
                break;
        } 
    }

    public void HandleKeyUp(KeyEventArgs e)
    {
        UpdateKeyState(e.Key, false);
    }

    //zapomnienie wszystkich wciśniętych klawiszy
    public void ResetInput()
    {
        _isWPressed = _isSPressed = _isAPressed = _isDPressed = false;
        _isQPressed = _isEPressed = false;
        _isSpacePressed = _isCPressed = _isVPressed = _isF1Pressed = false;
    }

    //zapisanie stanu klawisza ruchu
    private void UpdateKeyState(Key key, bool isPressed)
    {
        switch (key)
        {
            case Key.W: _isWPressed = isPressed; break;
            case Key.S: _isSPressed = isPressed; break;
            case Key.A: _isAPressed = isPressed; break;
            case Key.D: _isDPressed = isPressed; break;
            case Key.Q: _isQPressed = isPressed; break;
            case Key.E: _isEPressed = isPressed; break;
            case Key.Space: _isSpacePressed = isPressed; break;
            case Key.C: _isCPressed = isPressed; break;
            case Key.V: _isVPressed = isPressed; break;
            case Key.F1: _isF1Pressed = isPressed; break;
        }
    }

    private void UpdatePlayerUI()
    {
        Player player = _world.Player;

        //Pozycja gracza na radarze w px
        double playerPxX = player.X * PixelsPerMeter;
        double playerPxY = player.Y * PixelsPerMeter;

        //przesunięcie kropki
        Canvas.SetLeft(PlayerDot, playerPxX - 10);
        Canvas.SetTop(PlayerDot, playerPxY - 10);

        //rysowanie kreski(kierunek patrzenia)
        double radians = player.Rotation * Math.PI / 180.0;

        PlayerDirection.StartPoint = new Avalonia.Point(playerPxX, playerPxY);

        double endX = playerPxX + Math.Cos(radians) * 30;
        double endY = playerPxY + Math.Sin(radians) * 30;
        PlayerDirection.EndPoint = new Avalonia.Point(endX, endY);

        //pobranie aktualnego wymiaru okna do wyznaczenia jego środka
        double windowCenterX = Bounds.Width / 2;
        double windowCenterY = Bounds.Height / 2;

        //wyśrodkowanie widoku
        MainCanvas.RenderTransform = new TranslateTransform(
            windowCenterX - playerPxX,
            windowCenterY - playerPxY
            );
    }

    //wyjście z mapy: stop pętli gry i usunięcie wszystkich dźwięków tej mapy
    public void Dispose()
    {
        _gameLoop.Stop();

        foreach (var sound in _landmarkSounds)
            _audioEngine.RemoveSound(sound.SourceId);

        foreach (var ambient in _ambientSounds)
            _audioEngine.RemoveSound(ambient.SourceId);

        foreach (var sound in _movingSounds)
            _audioEngine.RemoveSound(sound.SourceId);

        _audioEngine.RemoveSound(_bumpSoundId);
        _audioEngine.RemoveSound(_successSoundId);
        _audioEngine.RemoveSound(_doorOpenSoundId);
        _audioEngine.RemoveSound(_doorCloseSoundId);
        _audioEngine.RemoveSound(_stepSoundId);

        _landmarkSounds.Clear();
        _ambientSounds.Clear();
        _movingSounds.Clear();
    }
}