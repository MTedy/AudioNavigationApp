using System;
using System.Collections.Generic;
using System.Text;

namespace App.UI
{
    //Sposób mówienia (czytnik ekranu albo syntezator)
    public interface ISpeech : IDisposable
    {
        //Wypowiada tekst; false = ten sposób jest teraz niedostepny
        bool TrySpeak(string text);

        //Przerywa bieżącą wypowiedź
        void Stop();
    }
}
