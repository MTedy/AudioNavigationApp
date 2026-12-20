using System;
using System.Collections.Generic;

namespace App.Core
{
    //Menu samogłosowe: lista pozycji wybieranych strzałkami, bez zawijania, z numeracją "2 z 4"
    public class VoiceMenu
    {
        public const string MainMenuTitle = "Menu główne";
        public const string QuitText = "Zakończ";
        public const string PauseTitle = "Pauza";
        public const string GoalMenuTitle = "Menu"; //po celu gra nie jest spauzowana, tylko skończona
        public const string ResumeText = "Wznów";
        public const string RestartText = "Rozpocznij od początku";
        public const string NoMapsText = "Brak poprawnych map.";
        public const string ChooseMapText = "Wybierz mapę";
        public const string MapMenuTitle = "Wybór mapy";
        public const string SettingsTitle = "Ustawienia";
        public const string ResetSettingsText = "Przywróć domyślne";
        public const string BackText = "Powrót";
        public const string NavigationHint = "Strzałki wybierają, Enter zatwierdza, F1 pomoc.";
        public const string SettingsHint = "Strzałki w lewo i w prawo zmieniają wartość.";

        private readonly List<VoiceMenuItem> _items;

        public string Title { get; }
        public string? Notice { get; } //dodatkowa informacja przed pozycją, np. brak map
        public string Hint { get; } //podpowiedź klawiszy w zapowiedzi menu
        public IReadOnlyList<VoiceMenuItem> Items => _items;
        public int SelectedIndex { get; private set; }
        public VoiceMenuItem SelectedItem => Items[SelectedIndex];

        public VoiceMenu(string title, IReadOnlyList<VoiceMenuItem> items, string? notice = null, string hint = NavigationHint)
        {
            if (items.Count == 0)
                throw new ArgumentException("Menu musi mieć co najmniej jedną pozycję.", nameof(items));

            Title = title;
            _items = new List<VoiceMenuItem>(items);
            Notice = notice;
            Hint = hint;
        }

        //"Poziom 1, 1 z 4"
        public string CurrentItemText => $"{SelectedItem.Text}, {SelectedIndex + 1} z {Items.Count}";

        //Zapowiedź po wejściu do menu; podpowiedź klawiszy tylko wtedy, gdy potrzebna (np. przy starcie programu)
        public string IntroText(bool includeHint)
        {
            var sentences = new List<string> { $"{Title}." };

            if (Notice != null)
                sentences.Add(Notice);

            sentences.Add($"{CurrentItemText}.");

            if (includeHint)
                sentences.Add(Hint);

            return string.Join(" ", sentences);
        }

        //false = nic się nie zmieniło (kraniec listy - bez zawijania)
        public bool MoveNext() => Select(SelectedIndex + 1);
        public bool MovePrevious() => Select(SelectedIndex - 1);
        public bool MoveFirst() => Select(0);
        public bool MoveLast() => Select(Items.Count - 1);

        //false = indeks poza listą albo ta pozycja jest już wybrana
        public bool Select(int index)
        {
            if (index < 0 || index >= Items.Count || index == SelectedIndex)
                return false;

            SelectedIndex = index;
            return true;
        }

        //Wybór pierwszej pozycji z danym poleceniem (np. powrót z ustawień na "Ustawienia"); false = brak takiej pozycji
        public bool SelectCommand(MenuCommand command)
        {
            int index = _items.FindIndex(item => item.Command == command);
            return index >= 0 && Select(index);
        }

        //Nowe teksty pozycji ustawień po zmianie wartości
        public void RefreshSettingTexts(GameSettings settings)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Setting is SettingKind kind)
                    _items[i] = _items[i] with { Text = SettingsText.FormatItem(settings, kind) };
            }
        }

        //Menu główne: "Wybierz mapę", "Kreator map", "Ustawienia" i "Zakończ" (mapy są w osobnym menu)
        public static VoiceMenu CreateMainMenu()
        {
            var items = new List<VoiceMenuItem>
            {
                new VoiceMenuItem(ChooseMapText, MenuCommand.ChooseMap),
                new VoiceMenuItem(CreatorTexts.Title, MenuCommand.Creator),
                new VoiceMenuItem(SettingsTitle, MenuCommand.Settings),
                new VoiceMenuItem(QuitText, MenuCommand.Quit)
            };

            return new VoiceMenu(MainMenuTitle, items);
        }

        //Wybór mapy: mapy (w kolejności z katalogu) i "Powrót"; bez map zostaje sam "Powrót" z informacją o braku map
        public static VoiceMenu CreateMapMenu(IReadOnlyList<MapEntry> maps)
        {
            var items = new List<VoiceMenuItem>();

            foreach (MapEntry map in maps)
                items.Add(new VoiceMenuItem(map.Name, MenuCommand.StartMap, map.Path));

            items.Add(new VoiceMenuItem(BackText, MenuCommand.Back));

            string? notice = maps.Count == 0 ? NoMapsText : null;
            return new VoiceMenu(MapMenuTitle, items, notice);
        }

        //Menu w trakcie gry (Escape): "Wznów" tylko wtedy, gdy jest do czego wracać (przed osiągnięciem celu)
        public static VoiceMenu CreatePauseMenu(bool canResume)
        {
            var items = new List<VoiceMenuItem>();

            if (canResume)
                items.Add(new VoiceMenuItem(ResumeText, MenuCommand.Resume));

            items.Add(new VoiceMenuItem(RestartText, MenuCommand.Restart));
            items.Add(new VoiceMenuItem(MainMenuTitle, MenuCommand.MainMenu));

            return new VoiceMenu(canResume ? PauseTitle : GoalMenuTitle, items);
        }

        //Ustawienia: wartości zmieniane strzałkami w lewo i w prawo, klucz API, "Przywróć domyślne", "Powrót"
        public static VoiceMenu CreateSettingsMenu(GameSettings settings, bool hasApiKey = false)
        {
            var items = new List<VoiceMenuItem>();

            foreach (SettingKind kind in new[] { SettingKind.MoveSpeed, SettingKind.StepLength, SettingKind.StepVolume })
                items.Add(new VoiceMenuItem(SettingsText.FormatItem(settings, kind), MenuCommand.None, Setting: kind));

            //klucz do kreatora map: Enter wkleja go ze schowka (samego klucza nigdy nie czytamy)
            items.Add(new VoiceMenuItem(hasApiKey ? CreatorTexts.ApiKeySet : CreatorTexts.ApiKeyMissing, MenuCommand.ApiKey));
            if (hasApiKey)
                items.Add(new VoiceMenuItem(CreatorTexts.DeleteApiKeyText, MenuCommand.DeleteApiKey));

            items.Add(new VoiceMenuItem(ResetSettingsText, MenuCommand.ResetSettings));
            items.Add(new VoiceMenuItem(BackText, MenuCommand.Back));

            return new VoiceMenu(SettingsTitle, items, hint: SettingsHint);
        }

        //Wynik kreatora: podsumowanie mapy jako informacja przed pozycjami; "Wróć do opisu" = Escape
        public static VoiceMenu CreateCreatorResultMenu(string summary)
        {
            var items = new List<VoiceMenuItem>
            {
                new VoiceMenuItem(CreatorTexts.SaveAndPlayText, MenuCommand.SaveAndPlay),
                new VoiceMenuItem(CreatorTexts.SaveText, MenuCommand.SaveMap),
                new VoiceMenuItem(CreatorTexts.RepeatSummaryText, MenuCommand.RepeatSummary),
                new VoiceMenuItem(CreatorTexts.BackToDescriptionText, MenuCommand.Back),
                new VoiceMenuItem(CreatorTexts.DiscardText, MenuCommand.DiscardMap)
            };

            return new VoiceMenu(CreatorTexts.ResultTitle, items, summary);
        }
    }
}
