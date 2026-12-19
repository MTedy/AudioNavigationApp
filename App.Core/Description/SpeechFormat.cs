using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Zmiana liczb na tekst do odczytania przez mowę
    public static class SpeechFormat
    {
        //Godziny zegara wzgledem gracza
        private static readonly string[] ClockHours =
        {
            "na dwunastej", "na pierwszej", "na drugiej", "na trzeciej", "na czwartej", "na piątej",
            "na szóstej", "na siódmej", "na ósmej", "na dziewiątej", "na dziesiątej", "na jedenastej"
        };

        public const double NearDistance = 0.5; //m - bliżej mówimy "tuż obok"
        public const double HalfMeterLimit = 10.0; //m - do tej odległości dokłaność pół metra, dalej całe metry.

        //Kąt względny
        public static string ClockDirection(double relativeAngle)
        {
            int hour = (int)Math.Round(relativeAngle / 30.0, MidpointRounding.AwayFromZero);
            hour = ((hour % 12) + 12) % 12; //-1 -> 11, 12 -> 0 

            return ClockHours[hour];
        }

        //Odległość w metrach
        //Bez ułamków dziesiętnych: syntezator potrafi przeczytać 2.5 jak datę
        public static string Distance(double meters)
        {
            if (meters < NearDistance)
                return "tuż obok";

            if (meters >= HalfMeterLimit)
                return Meters((int)Math.Round(meters, MidpointRounding.AwayFromZero));

            //zaokraglenie do pół metra
            int halves = (int)Math.Round(meters * 2.0, MidpointRounding.AwayFromZero);
            int whole = halves / 2;
            bool hasHalf = halves % 2 == 1;

            if (!hasHalf)
                return Meters(whole);

            if (whole == 0)
                return "pół metra";

            if (whole == 1)
                return "półtora metra";

            return $"{whole} i pół metra";
        }

        //Liczba z odmianą rzeczownika: 1 centymetr, 2 centymetry, 5 centymetrów, 22 centymetry, 12 centymetrów
        public static string Count(int count, string one, string few, string many)
        {
            if (count == 1)
                return $"1 {one}";

            int lastDigit = count % 10;
            int lastTwoDigits = count % 100;

            if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14))
                return $"{count} {few}";

            return $"{count} {many}";
        }

        //Liczba całych metrów z poprawną odmianą
        public static string Meters(int count)
        {
            if (count == 1)
                return "1 metr";

            int lastDigit = count % 10;
            int lastTwoDigits = count % 100;

            if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14))
                return $"{count} metry";

            return $"{count} metrów";
        }
    }
}
