using System;
using System.Collections.Generic;
using System.Runtime.Versioning;
using System.Speech.Synthesis;
using System.Text;

namespace App.UI
{
    //Mowa wbudowanym syntezatorem windows (SAPI) - na wypadek niedziałającego NVDA
    [SupportedOSPlatform("windows")]
    internal class SapiSpeech : ISpeech
    {
        private SpeechSynthesizer? _synthesizer; //null = syntezator niedostępny

        public SapiSpeech()
        {
            try
            {
                _synthesizer = new SpeechSynthesizer();
                _synthesizer.SetOutputToDefaultAudioDevice();

                //polski głos (jeśli dostępny - Paulina inaczej domyślny głos systemu)
                foreach (InstalledVoice voice in _synthesizer.GetInstalledVoices())
                {
                    if (voice.Enabled && voice.VoiceInfo.Culture?.TwoLetterISOLanguageName == "pl" && voice.VoiceInfo.Name != null)
                    {
                        _synthesizer.SelectVoice(voice.VoiceInfo.Name);
                        break;
                    }
                }
            }
            catch (Exception)
            {
                //brak SAPI albo brak głosów - gra działa bez mowy
                _synthesizer?.Dispose();
                _synthesizer = null;
            }
        }

        public bool TrySpeak(string text)
        {
            if (_synthesizer == null)
                return false;

            try
            {
                //asynchroniczne - synchroniczne zatrzymało by grę na cxzas wypowiedzi
                _synthesizer.SpeakAsyncCancelAll();
                _synthesizer.SpeakAsync(text);
                return true;
            }
            catch (Exception)
            {
                //np. odłączone słuchawki
                return false;
            }
        }

        public void Stop()
        {
            try
            {
                _synthesizer?.SpeakAsyncCancelAll();
            }
            catch (Exception)
            {
                //urządzenie zniknęło - nie ma czego przerywać
            }
        }

        public void Dispose()
        {
            _synthesizer?.Dispose();
            _synthesizer= null;
        }
    }
}
