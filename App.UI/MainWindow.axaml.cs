using App.Audio;
using App.Core;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace App.UI;

public partial class MainWindow : Window
{
    private readonly AudioEngine _audioEngine; //silnik dźwięku przestrzennego
    private readonly DispatcherTimer _gameLoop;
    private readonly Stopwatch _frameTimer = new Stopwatch();

    private GameWorld? _world; //świat gry (mapa + gracz), null jak mapa się nie wczyta

    //stany klawiszy
    private bool _isWPressed, _isSPressed, _isAPressed, _isDPressed; //Poruszanie WSAD
    private bool _isQPressed, _isEPressed; //Obrót QE

    private int _bumpSoundId = -1; //ID dźwięku odtwarzanego przy kontakcie ze ścianą
    private int _successSoundId = -1; //ID dźwięku odtwarzanego po dojściu do celu

    private readonly Dictionary<SoundLandmark, int> _loopingSounds = new Dictionary<SoundLandmark, int>(); //mapowanie punktu dźwiękowego

    private const double PixelsPerMeter = 20.0; //Skla 1m = 20px
    private const double BumpSoundDistance = 1.0; //odległość dźwięku uderzenia od gracza w kierunku ruchu
    

    public MainWindow()
    {
        InitializeComponent();

        _audioEngine = new AudioEngine();
        _audioEngine.Initialize();

        _bumpSoundId = _audioEngine.LoadOneShotSound("bump.wav");
        _successSoundId = _audioEngine.LoadOneShotSound("sukces.wav", relativeToListener: true);

        LoadMap("poziom1.json");

        //pętla gry
        _gameLoop = new DispatcherTimer();
        _gameLoop.Interval = TimeSpan.FromMilliseconds(16);
        _gameLoop.Tick += GameLoop_Tick;
        _frameTimer.Start();
        _gameLoop.Start();

        UpdatePlayerUI();
    }

    //wczytywanie mapy
    private void LoadMap(string filePath)
    {
        _world = null;

        if (!File.Exists(filePath))
        {
            TelemetryText.Text = $"Nie można wczytać mapy: {filePath}";
            return;
        }

        string json = File.ReadAllText(filePath);
        Map? map = JsonSerializer.Deserialize<Map>(json);

        if (map == null)
        {
            TelemetryText.Text = $"Nie można wczytać mapy: {filePath}";
            return;
        }

        string? error = map.Validate();
        if (error != null)
        {
            TelemetryText.Text = $"Błędna mapa: {filePath}: {error}";
            return;
        }

        _world = new GameWorld(map);

        //Tytuł
        Title = $"Nawigacja Audio - {map.MapName}";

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

            int sourceId = _audioEngine.AddLoopingSoundSource(landmark.AudioFile, landmark.X, landmark.Y);
            _loopingSounds.Add(landmark, sourceId);
        }

        //Rysowanie ścian
        foreach (var wall in  map.Walls)
        {
            Line wallLine = new Line
            {
                StartPoint = new Avalonia.Point(wall.StartX * PixelsPerMeter, wall.StartY * PixelsPerMeter),
                EndPoint = new Avalonia.Point(wall.EndX * PixelsPerMeter, wall.EndY * PixelsPerMeter),
                Stroke = Brushes.Yellow,
                StrokeThickness = 4
            };

            MainCanvas.Children.Add(wallLine);
        }
    }

    private void GameLoop_Tick(object?  sender, EventArgs e)
    {
        double deltaTime = _frameTimer.Elapsed.TotalSeconds;
        _frameTimer.Restart();

        if (_world == null) return;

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
        UpdateSoundSources();

        //dźwięk w momencie uderzenia
        if (_world.JustBumped)
        {
            Point2D bumpPoint = player.Position + _world.BumpDirection * BumpSoundDistance;
            _audioEngine.PlaySoundAt(_bumpSoundId, bumpPoint.X, bumpPoint.Y);
        }

        //dojście do celu
        if (_world.JustReachedGoal)
        {
            foreach (int sourceId in _loopingSounds.Values)
                _audioEngine.StopSound(sourceId);

            _audioEngine.PlaySound(_successSoundId);
        }

        UpdateTelemetry();        

        if (_isWPressed || _isSPressed || _isAPressed || _isDPressed || _isQPressed || _isEPressed)
        {
            UpdatePlayerUI();
        }      
    }

    //pozycja słuchacza oraz pozycja i głośność źródeł (okluzja i dyfrakcja)
    private void UpdateSoundSources()
    {
        if (_world == null) return;

        Player player = _world.Player;

        _audioEngine.UpdateListener(player.X, player.Y, player.Rotation);

        foreach (var landmark in _world.Map.Landmarks)
        {
            if (_loopingSounds.TryGetValue(landmark, out int sourceId))
            {
                SoundPath path = SoundPropagation.Compute(player.Position, landmark.Position, _world.Map.Walls);

                _audioEngine.SetSourceVolume(sourceId, (float)path.Gain);
                _audioEngine.UpdateSourcePosition(sourceId, path.VirtualPosition.X, path.VirtualPosition.Y);
            }
        }
    }

    //telemetria dla widzącego opiekuna
    private void UpdateTelemetry()
    {
        if (_world == null) return;

        if (_world.IsGoalReached)
        {
            TelemetryText.Text = "Cel osiągnięty! R - zagraj ponownie";
            return;
        }

        Player player = _world.Player;

        var telemetry = new StringBuilder();
        telemetry.AppendLine($"X: {player.X:F1} m | Y: {player.Y:F1} m | Kąt: {Math.Round(player.Rotation)}° | Ściany: {_world.Map.Walls.Count}");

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

        TelemetryText.Text = telemetry.ToString();
    }

    //restart mapy po dojściu do celu
    private void RestartGame()
    {
        if (_world == null) return;

        _audioEngine.StopSound(_successSoundId);
        _world.Reset();

        //najpierw nowa pozycja i głośność źródeł, dopiero potem włączenie pętli
        UpdateSoundSources();

        foreach (int sourceId in _loopingSounds.Values)
            _audioEngine.PlaySound(sourceId);

        UpdateTelemetry();
        UpdatePlayerUI();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        //R działa tylko po dojściu do celu (leży obok E, łatwo trafić przypadkiem)
        if (e.Key == Key.R && _world != null && _world.IsGoalReached)
        {
            RestartGame();
            return;
        }

        UpdateKeyState(e.Key, true);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        UpdateKeyState(e.Key, false);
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
        }
    }

    private void UpdatePlayerUI()
    {
        if (_world == null) return;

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
}