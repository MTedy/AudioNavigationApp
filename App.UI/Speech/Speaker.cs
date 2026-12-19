using System;
using System.Collections.Generic;
using System.Text;

namespace App.UI
{
    //Komunikaty mowy dla gracza
    public class Speaker : IDisposable
    {
        private readonly List<ISpeech> _speeches = new List<ISpeech>(); //w kolejności ważności

        public Speaker()
        {
            _speeches.Add(new NvdaSpeech());

            if (OperatingSystem.IsWindows())
                _speeches.Add(new SapiSpeech());
        }

        //Nowy komunikat przerywa poprzedni
        public void Speak(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            Stop(); //np. nvda włączona podczas wypowiedzi

            foreach (ISpeech speech in _speeches)
            {
                if (speech.TrySpeak(text))
                    return;
            }
        }

        public void Stop()
        {
            foreach (ISpeech speech in _speeches)
                speech.Stop();
        }

        public void Dispose()
        {
            foreach (ISpeech speech in _speeches)
                speech.Dispose();
        }
    }
}
