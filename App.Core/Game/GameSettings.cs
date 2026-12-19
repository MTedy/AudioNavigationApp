using System;

namespace App.Core
{
    //Ustawienia gracza (zmieniane w menu, zapisywane do pliku przez SettingsStore)
    //Domyślne wartości przy właściwościach - brak pola w starym pliku daje wartość domyślną, a nie 0
    public class GameSettings
    {
        public const double DefaultMoveSpeed = 1.4; //m/s - tempo spokojnego chodu
        public const double MinMoveSpeed = 0.5;
        public const double MaxMoveSpeed = 3.0;
        public const double MoveSpeedStep = 0.1;

        public const double DefaultStepLength = 0.7; //m - droga między dźwiękami kroków
        public const double MinStepLength = 0.3;
        public const double MaxStepLength = 1.2;
        public const double StepLengthStep = 0.05;

        public const double DefaultStepVolume = 0.5; //0 = kroki wyłączone, 1 = pełna głośność pliku
        public const double MinStepVolume = 0.0;
        public const double MaxStepVolume = 1.0;
        public const double StepVolumeStep = 0.1;

        public double MoveSpeed { get; set; } = DefaultMoveSpeed;
        public double StepLength { get; set; } = DefaultStepLength;
        public double StepVolume { get; set; } = DefaultStepVolume;

        //Zmiana o jeden krok w górę (+1) albo w dół (-1); false = już na krańcu zakresu
        public bool Adjust(SettingKind kind, int direction)
        {
            var (step, min, max) = Range(kind);
            double old = Get(kind);
            double next = Math.Round(Math.Clamp(old + Math.Sign(direction) * step, min, max), 2); //bez błędów typu 1,4000000001

            if (Math.Abs(next - old) < 1e-9)
                return false;

            Set(kind, next);
            return true;
        }

        public void ResetToDefaults()
        {
            MoveSpeed = DefaultMoveSpeed;
            StepLength = DefaultStepLength;
            StepVolume = DefaultStepVolume;
        }

        //Wartości spoza zakresu (np. z ręcznie poprawionego pliku) sprowadzone do dozwolonych
        public void Normalize()
        {
            MoveSpeed = Limit(MoveSpeed, MinMoveSpeed, MaxMoveSpeed, DefaultMoveSpeed);
            StepLength = Limit(StepLength, MinStepLength, MaxStepLength, DefaultStepLength);
            StepVolume = Limit(StepVolume, MinStepVolume, MaxStepVolume, DefaultStepVolume);
        }

        public double Get(SettingKind kind)
        {
            switch (kind)
            {
                case SettingKind.MoveSpeed: return MoveSpeed;
                case SettingKind.StepLength: return StepLength;
                default: return StepVolume;
            }
        }

        private void Set(SettingKind kind, double value)
        {
            switch (kind)
            {
                case SettingKind.MoveSpeed: MoveSpeed = value; break;
                case SettingKind.StepLength: StepLength = value; break;
                default: StepVolume = value; break;
            }
        }

        //Krok zmiany i zakres ustawienia
        private static (double Step, double Min, double Max) Range(SettingKind kind)
        {
            switch (kind)
            {
                case SettingKind.MoveSpeed: return (MoveSpeedStep, MinMoveSpeed, MaxMoveSpeed);
                case SettingKind.StepLength: return (StepLengthStep, MinStepLength, MaxStepLength);
                default: return (StepVolumeStep, MinStepVolume, MaxStepVolume);
            }
        }

        private static double Limit(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return fallback;

            return Math.Clamp(value, min, max);
        }
    }
}
