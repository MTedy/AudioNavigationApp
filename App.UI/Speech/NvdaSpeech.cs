using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace App.UI
{
    //Mowa przez czytnik NVDA
    //Mówi głosem i tempem ustawionym w NVDA
    public class NvdaSpeech : ISpeech
    {
        private const string DllName = "nvdaControllerClient.dll";

        //funkcje biblioteki zwracają 0 = sukces
        [DllImport(DllName)]
        private static extern int nvdaController_testIfRunning();

        [DllImport(DllName, CharSet = CharSet.Unicode)]
        private static extern int nvdaController_speakText(string text);

        [DllImport(DllName)]
        private static extern int nvdaController_cancelSpeech();

        private bool _isLibraryMissing; //brak dll - nie próbujemy ponownie

        public bool TrySpeak(string text)
        {
            if (_isLibraryMissing) 
                return false;

            try
            {
                //NVDA mogła zostać włączona lub wyłączona w trakcie
                if (nvdaController_testIfRunning() != 0)
                    return false;

                //speakText dopisuje do kolejki NVDA - przerywamy poprzedni komunikat
                nvdaController_cancelSpeech();
                return nvdaController_speakText(text) == 0;
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
            {
                _isLibraryMissing = true;
                return false;
            }
        }

        public void Stop()
        {
            if (_isLibraryMissing)
                return;

            try
            {
                nvdaController_cancelSpeech();
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
            {
                _isLibraryMissing = true;
            }
        }

        public void Dispose()
        {
            //nic do zwolnienia - NVDA działa jako osobny program
        }
    }
}
