using App.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System;
using System.Collections.Generic;

namespace App.UI;

//Widok menu: lista pozycji czytana przez naszą mowę; strzałki, Home/End, Enter, Escape, F1; mysz dla opiekuna
//Escape i pozycja "Powrót" robią to samo - wyjście z tego menu (co dalej, decyduje okno)
//W ustawieniach strzałki w lewo i w prawo zmieniają wartość wybranej pozycji
public partial class MenuView : UserControl, IScreen
{
    private readonly VoiceMenu _menu;
    private readonly Speaker _speaker;
    private readonly Action<VoiceMenuItem> _onSelect; //co zrobić z zatwierdzoną pozycją (decyduje okno)
    private readonly Action? _onBack; //Escape i "Powrót" (pauza = powrót do gry, podmenu = powrót do menu głównego); null = Escape nic nie robi
    private readonly string _helpText; //tekst pod F1
    private readonly GameSettings? _settings; //tylko w menu ustawień
    private readonly Action<SettingKind>? _onSettingChanged; //np. podgląd głośności kroku (decyduje okno)

    private readonly List<Border> _itemBorders = new List<Border>();
    private readonly List<TextBlock> _itemTexts = new List<TextBlock>();
    private readonly HashSet<Key> _pressedKeys = new HashSet<Key>(); //wciśnięte klawisze - do odróżnienia świeżego wciśnięcia od przytrzymania

    private static readonly IBrush SelectedBrush = Brushes.DodgerBlue;

    public MenuView(VoiceMenu menu, Speaker speaker, Action<VoiceMenuItem> onSelect, Action? onBack = null,
        string? helpText = null, GameSettings? settings = null, Action<SettingKind>? onSettingChanged = null)
    {
        InitializeComponent();

        _menu = menu;
        _speaker = speaker;
        _onSelect = onSelect;
        _onBack = onBack;
        _helpText = helpText ?? (onBack != null ? $"{HelpTexts.MenuHelp} {HelpTexts.MenuEscapeHelp}" : HelpTexts.MenuHelp);
        _settings = settings;
        _onSettingChanged = onSettingChanged;

        TitleText.Text = menu.Title;

        if (menu.Notice != null)
        {
            NoticeText.Text = menu.Notice;
            NoticeText.IsVisible = true;
        }

        for (int i = 0; i < menu.Items.Count; i++)
        {
            TextBlock text = new TextBlock
            {
                Text = menu.Items[i].Text,
                Foreground = Brushes.White,
                FontSize = 18
            };
            AutomationProperties.SetAccessibilityView(text, AccessibilityView.Raw);

            //Border, nie Button - Button przejmuje fokus i sam obsługuje Enter/Spację
            Border border = new Border
            {
                Child = text,
                Padding = new Thickness(8, 4),
                Background = Brushes.Transparent, //przezroczyste tło łapie kliknięcia
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            AutomationProperties.SetAccessibilityView(border, AccessibilityView.Raw);

            int index = i; //kopia dla lambdy
            border.PointerPressed += (sender, e) => OnItemClicked(index, e);

            ItemsPanel.Children.Add(border);
            _itemBorders.Add(border);
            _itemTexts.Add(text);
        }

        RefreshSelection();
    }

    //zapowiedź menu (z podpowiedzią klawiszy przy pierwszym wejściu); prefix = wcześniejszy komunikat, np. "Mapa zapisana."
    public void Announce(bool includeHint, string? prefix = null)
    {
        string intro = _menu.IntroText(includeHint);
        _speaker.Speak(prefix != null ? $"{prefix} {intro}" : intro);
    }

    //nowe wartości ustawień na ekranie (np. po "Przywróć domyślne")
    public void RefreshSettings()
    {
        if (_settings == null)
            return;

        _menu.RefreshSettingTexts(_settings);
        RefreshTexts();
    }

    public void HandleKeyDown(KeyEventArgs e)
    {
        bool isFresh = _pressedKeys.Add(e.Key); //false = klawisz przytrzymany (powtórzenie)

        switch (e.Key)
        {
            case Key.Down: Move(_menu.MoveNext(), isFresh); break;
            case Key.Up: Move(_menu.MovePrevious(), isFresh); break;
            case Key.Home: Move(_menu.MoveFirst(), isFresh); break;
            case Key.End: Move(_menu.MoveLast(), isFresh); break;

            case Key.Right: AdjustSetting(+1, isFresh); break;
            case Key.Left: AdjustSetting(-1, isFresh); break;

            case Key.Enter:
                if (isFresh)
                    Activate();
                break;

            case Key.Escape:
                if (isFresh && _onBack != null)
                    _onBack();
                break;

            case Key.F1:
                if (isFresh)
                    _speaker.Speak(_helpText);
                break;

            default:
                return; //inne klawisze nie są nasze
        }

        e.Handled = true;
    }

    public void HandleKeyUp(KeyEventArgs e)
    {
        _pressedKeys.Remove(e.Key);
    }

    public void ResetInput()
    {
        _pressedKeys.Clear();
    }

    //po ruchu czytamy pozycję; na krańcu listy powtarzamy ją tylko przy świeżym wciśnięciu (przytrzymana strzałka nie jąka mową)
    private void Move(bool moved, bool isFresh)
    {
        if (!moved && !isFresh)
            return;

        RefreshSelection();
        _speaker.Speak(_menu.CurrentItemText);
    }

    //strzałka w lewo/prawo na pozycji ustawienia: zmiana o jeden krok; czytamy samą wartość (przytrzymana strzałka nie ucina liczby nazwą)
    private void AdjustSetting(int direction, bool isFresh)
    {
        if (_settings == null || _menu.SelectedItem.Setting is not SettingKind kind)
            return;

        bool changed = _settings.Adjust(kind, direction);

        if (!changed && !isFresh)
            return; //przytrzymana strzałka na krańcu zakresu - cisza

        if (changed)
        {
            _menu.RefreshSettingTexts(_settings);
            RefreshTexts();
            _onSettingChanged?.Invoke(kind);
        }

        _speaker.Speak(SettingsText.FormatValue(_settings, kind));
    }

    //Enter: zwykła pozycja - zatwierdzenie; ustawienie - podpowiedź, jak je zmienić
    private void Activate()
    {
        if (_menu.SelectedItem.Setting != null)
        {
            _speaker.Speak(_menu.Hint);
            return;
        }

        Confirm(_menu.SelectedItem);
    }

    //zatwierdzenie pozycji: "Powrót" działa jak Escape (nigdy nie trafia do okna), reszta trafia do okna
    private void Confirm(VoiceMenuItem item)
    {
        if (item.Command == MenuCommand.Back)
        {
            _onBack?.Invoke();
            return;
        }

        _onSelect(item);
    }

    //kliknięcie lewym przyciskiem: zwykła pozycja - wybór i zatwierdzenie; ustawienie - tylko wybór (dla widzącego opiekuna)
    private void OnItemClicked(int index, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        e.Handled = true;
        _menu.Select(index);
        RefreshSelection();

        if (_menu.SelectedItem.Setting != null)
            _speaker.Speak(_menu.CurrentItemText);
        else
            Confirm(_menu.SelectedItem);
    }

    //teksty pozycji z modelu menu
    private void RefreshTexts()
    {
        for (int i = 0; i < _itemTexts.Count; i++)
            _itemTexts[i].Text = _menu.Items[i].Text;
    }

    //podświetlenie wybranej pozycji
    private void RefreshSelection()
    {
        for (int i = 0; i < _itemBorders.Count; i++)
            _itemBorders[i].Background = i == _menu.SelectedIndex ? SelectedBrush : Brushes.Transparent;
    }
}
