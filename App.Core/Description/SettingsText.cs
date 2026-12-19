using System;
using System.Globalization;

namespace App.Core
{
    //Teksty ustawień do menu, np. "Prędkość chodu: 1,4 metra na sekundę"
    public static class SettingsText
    {
        //zawsze przecinek (na angielskim Windows ToString dałby kropkę, a syntezator czyta "1.4" jak datę)
        private static readonly NumberFormatInfo DecimalComma = new NumberFormatInfo { NumberDecimalSeparator = "," };

        //Pozycja menu: "Nazwa: wartość"
        public static string FormatItem(GameSettings settings, SettingKind kind)
        {
            return $"{Label(kind)}: {FormatValue(settings, kind)}";
        }

        //Sama wartość (czytana przy zmianie strzałką w lewo/prawo)
        public static string FormatValue(GameSettings settings, SettingKind kind)
        {
            switch (kind)
            {
                case SettingKind.MoveSpeed:
                    return Speed(settings.MoveSpeed);

                case SettingKind.StepLength:
                    int centimeters = (int)Math.Round(settings.StepLength * 100, MidpointRounding.AwayFromZero);
                    return SpeechFormat.Count(centimeters, "centymetr", "centymetry", "centymetrów");

                default:
                    int percent = (int)Math.Round(settings.StepVolume * 100, MidpointRounding.AwayFromZero);
                    return percent == 0 ? "wyłączone" : $"{percent} procent";
            }
        }

        private static string Label(SettingKind kind)
        {
            switch (kind)
            {
                case SettingKind.MoveSpeed: return "Prędkość chodu";
                case SettingKind.StepLength: return "Długość kroku";
                default: return "Głośność kroków";
            }
        }

        //"1 metr na sekundę", "2 metry na sekundę", "1,4 metra na sekundę"
        private static string Speed(double metersPerSecond)
        {
            double rounded = Math.Round(metersPerSecond, 1, MidpointRounding.AwayFromZero);

            if (Math.Abs(rounded - Math.Round(rounded)) < 1e-9)
                return $"{SpeechFormat.Meters((int)Math.Round(rounded))} na sekundę";

            return $"{rounded.ToString("0.0", DecimalComma)} metra na sekundę";
        }
    }
}
