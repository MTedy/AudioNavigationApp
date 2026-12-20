using App.Core;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace App.UI;

//Kreator map: pole opisu (czytane przez NVDA), Enter tworzy mapę przez LLM, Escape przerywa albo wraca
//Gotowa mapa trafia do okna (onMapReady) - zapis i gra są poza tym widokiem
public partial class CreatorView : UserControl, IScreen, IDisposable
{
    private static readonly TimeSpan IntroDelay = TimeSpan.FromMilliseconds(400); //po odczycie pola przez NVDA
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15); //cisza dłuższa niż to = "Nadal tworzę mapę."

    private readonly Speaker _speaker;
    private readonly SoundCatalog _catalog;
    private readonly Func<IMapLlmClient?> _createClient; //null = brak klucza API
    private readonly Action<Map, string> _onMapReady; //mapa i opis, z którego powstała
    private readonly Action _onBack;
    private readonly string _introText;
    private readonly DispatcherTimer _introTimer;
    private readonly DispatcherTimer _heartbeatTimer;
    private readonly HashSet<Key> _pressedKeys = new HashSet<Key>();

    private CancellationTokenSource? _generation; //null = nic się nie tworzy
    private bool _disposed;

    //Ctrl (także prawy Alt przy polskich literach) nie może tu uciszać mowy
    public bool AllowsTextInput => true;

    private bool IsGenerating => _generation != null;

    public CreatorView(Speaker speaker, SoundCatalog catalog, Func<IMapLlmClient?> createClient,
        Action<Map, string> onMapReady, Action onBack, string description = "", bool returning = false)
    {
        InitializeComponent();

        _speaker = speaker;
        _catalog = catalog;
        _createClient = createClient;
        _onMapReady = onMapReady;
        _onBack = onBack;
        _introText = returning ? CreatorTexts.ReturnedIntro : CreatorTexts.Intro;

        DescriptionBox.Text = description;

        _introTimer = new DispatcherTimer { Interval = IntroDelay };
        _introTimer.Tick += (sender, e) =>
        {
            _introTimer.Stop();
            _speaker.Speak(_introText);
        };

        _heartbeatTimer = new DispatcherTimer { Interval = HeartbeatInterval };
        _heartbeatTimer.Tick += (sender, e) => Say(CreatorTexts.StillWorking);

        //fokus w polu po pełnym załadowaniu widoku (wcześniej pole nie przyjmuje fokusu), zapowiedź chwilę później;
        //zapowiedź przerywa każdy klawisz (HandleKeyDown), także Ctrl+V
        Loaded += (sender, e) => Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || TopLevel.GetTopLevel(this) == null)
                return; //widok zamknięty, zanim zdążył się pokazać

            DescriptionBox.Focus();
            DescriptionBox.CaretIndex = DescriptionBox.Text?.Length ?? 0;
            _introTimer.Start();
        }, DispatcherPriority.Loaded);
    }

    public void HandleKeyDown(KeyEventArgs e)
    {
        _introTimer.Stop();
        bool isFresh = _pressedKeys.Add(e.Key); //false = klawisz przytrzymany

        switch (e.Key)
        {
            case Key.Enter:
                if (isFresh)
                {
                    if (IsGenerating)
                        _speaker.Speak(CreatorTexts.AlreadyWorking);
                    else
                        _ = GenerateAsync();
                }
                break;

            case Key.Escape:
                if (isFresh)
                {
                    if (IsGenerating)
                        _generation!.Cancel(); //komunikat "Przerwano." po zakończeniu zadania
                    else
                        _onBack();
                }
                break;

            case Key.F1:
                if (isFresh)
                    _speaker.Speak(HelpTexts.CreatorHelp);
                break;

            case Key.F2:
                if (isFresh)
                {
                    string text = Normalize(DescriptionBox.Text);
                    _speaker.Speak(text.Length > 0 ? text : CreatorTexts.EmptyField);
                }
                break;

            default:
                return; //reszta klawiszy należy do pola tekstowego
        }

        e.Handled = true;
    }

    public void HandleKeyUp(KeyEventArgs e)
    {
        _pressedKeys.Remove(e.Key);
    }

    //utrata fokusu okna albo zmiana widoku: bez spóźnionej zapowiedzi
    public void ResetInput()
    {
        _pressedKeys.Clear();
        _introTimer.Stop();
    }

    //Tworzenie mapy: pole tylko do odczytu (fokus zostaje), komunikaty postępu, na końcu mapa albo komunikat błędu
    private async Task GenerateAsync()
    {
        string description = Normalize(DescriptionBox.Text);
        if (description.Length == 0)
        {
            _speaker.Speak(CreatorTexts.EmptyDescription);
            return;
        }

        IMapLlmClient? client = _createClient();
        if (client == null)
        {
            _speaker.Speak(CreatorTexts.NoApiKey);
            return;
        }

        _generation = new CancellationTokenSource();
        CancellationToken token = _generation.Token;
        DescriptionBox.IsReadOnly = true;
        StatusText.Text = "Tworzę mapę…";
        Say(CreatorTexts.Started);

        //Progress wraca na wątek interfejsu; próba 1 ma już komunikat startowy
        var progress = new Progress<int>(attempt =>
        {
            if (attempt > 1 && IsGenerating)
            {
                StatusText.Text = $"Próba {attempt} z {MapGenerator.MaxAttempts}…";
                Say(CreatorTexts.Attempt(attempt, MapGenerator.MaxAttempts));
            }
        });

        string? message = null;
        try
        {
            GenerationResult result = await new MapGenerator(client, _catalog).GenerateAsync(description, progress, token);
            if (_disposed)
                return; //widok zamknięty w trakcie - wynik nikomu niepotrzebny

            if (result.Map != null)
            {
                Finish();
                _onMapReady(result.Map, DescriptionBox.Text ?? string.Empty);
                return;
            }

            Debug.WriteLine($"Kreator: {result.Attempts} prób bez poprawnej mapy: {string.Join(" | ", result.Errors)}");
            message = CreatorTexts.Failed;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            message = CreatorTexts.Cancelled;
        }
        catch (MapLlmException ex)
        {
            Debug.WriteLine($"Kreator: {ex.Message} {ex.Details}");
            message = ex.Message;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Kreator: {ex}");
            message = CreatorTexts.Unexpected;
        }

        if (_disposed)
            return;

        Finish();
        _speaker.Speak(message);
    }

    //koniec tworzenia: pole znowu do edycji, kursor tam, gdzie był
    private void Finish()
    {
        _heartbeatTimer.Stop();
        _generation?.Dispose();
        _generation = null;
        DescriptionBox.IsReadOnly = false;
        StatusText.Text = string.Empty;
        DescriptionBox.Focus();
    }

    //komunikat w trakcie tworzenia; po nim znowu 15 s ciszy do "Nadal tworzę mapę." (żeby nie uciąć ważniejszego)
    private void Say(string text)
    {
        _speaker.Speak(text);
        _heartbeatTimer.Stop();
        if (IsGenerating)
            _heartbeatTimer.Start();
    }

    //opis w jednej linii (wklejony tekst mógł mieć znaki nowej linii)
    private static string Normalize(string? text)
    {
        return Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();
    }

    //zamknięcie widoku: przerwanie tworzenia, zatrzymanie zegarów
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _introTimer.Stop();
        _heartbeatTimer.Stop();
        _generation?.Cancel();
    }
}
