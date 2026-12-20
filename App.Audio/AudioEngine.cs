using App.Core;
using OpenTK.Audio.OpenAL;

namespace App.Audio
{
    public class AudioEngine : IDisposable
    {
        private ALDevice _device;
        private ALContext _context;

        //Każde źródło ma WŁASNY bufor (1:1) - zapamiętany, żeby można było oba zwolnić
        //(przy współdzieleniu buforów RemoveSound usunąłby bufor innym źródłom)
        private readonly Dictionary<int, int> _sourceBuffers = new Dictionary<int, int>();

        //Zasięgi źródeł w metrach (2 i 800px / 20)
        public const float DefaultReferenceDistance = (float)SoundPropagation.ReferenceDistance;
        public const float DefaultMaxDistance = (float)SoundPropagation.MaxDistance;
        public const float DefaultRolloffFactor = (float)SoundPropagation.RolloffFactor;

        public void Initialize()
        {
            //Otwarcie domyślnego urządzenia audio
            _device = ALC.OpenDevice(null);

            //Utworzenie i aktywacja kontekstu OpenAL
            _context = ALC.CreateContext(_device, (int[]?)null);
            ALC.MakeContextCurrent(_context);

            //Model zasięgu dźwięku (liniowe wygaszanie z ograniczeniem)
            AL.DistanceModel(ALDistanceModel.ExponentDistanceClamped);
        }

        public void UpdateListener(double x,  double y, double rotationDegrees)
        {
            //Pozycja słuchacza (gracza)
            AL.Listener(ALListener3f.Position, (float)x, 0f, (float)y);

            //Kierunek patrzenia wyliczony z obrotu gracza
            double radians = rotationDegrees * Math.PI / 180.0;
            float lookX = (float)Math.Cos(radians);
            float lookZ = (float)Math.Sin(radians);

            float[] orientation = { lookX, 0f, lookZ, 0f, 1f, 0f };
            AL.Listener(ALListenerfv.Orientation, ref orientation[0]);
        }

        //Tworzy zapętlone źródło dźwięku (punkt orientacyjny) w danym miejscu (jeszcze nie gra)
        //rolloff - jak szybko dźwięk cichnie z odległością (ten sam co w SoundPropagation dla tego źródła)
        public int AddLoopingSoundSource(string filePath, double x, double y, float referenceDistance = DefaultReferenceDistance,
            float maxDistance = DefaultMaxDistance, float rolloffFactor = DefaultRolloffFactor)
        {
            if (!File.Exists(filePath)) return -1;

            //Bufor i wirtualny głośnik
            int buffer = AL.GenBuffer();
            int source = AL.GenSource();

            //Odczytanie nagłówka pliku wav
            using (FileStream stream = File.OpenRead(filePath)) 
            using (BinaryReader reader = new BinaryReader(stream))
            {
                reader.ReadBytes(22);
                short channels = reader.ReadInt16();
                int sampleRate = reader.ReadInt32();
                reader.ReadBytes(6);
                short bitsPerSample = reader.ReadInt16();
                reader.ReadBytes(4);
                int dataSize = reader.ReadInt32();

                byte[] audioData = reader.ReadBytes(dataSize);

                ALFormat format = ALFormat.Mono16;
                if (channels == 1 && bitsPerSample == 8) format = ALFormat.Mono8;
                else if (channels == 1 && bitsPerSample == 16) format = ALFormat.Mono16;
                else if (channels == 2 && bitsPerSample == 8) format = ALFormat.Stereo8;
                else if (channels == 2 && bitsPerSample == 16) format = ALFormat.Stereo16;

                AL.BufferData(buffer, format, audioData, sampleRate);
            }

            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourceb.Looping, true);

            AL.Source(source, ALSource3f.Position, (float)x, 0f, (float)y);

            //Zasięg i tłumienie dźwięku w zależności od odległości
            AL.Source(source, ALSourcef.ReferenceDistance, referenceDistance);

            AL.Source(source, ALSourcef.MaxDistance, maxDistance);

            AL.Source(source, ALSourcef.RolloffFactor, rolloffFactor);

            _sourceBuffers[source] = buffer;
            return source;
        }

        //Tworzy zapętlony dźwięk tła strefy
        public int AddAmbientSource(string filePath)
        {
            int source = AddLoopingSoundSource(filePath, 0, 0);

            if (source != -1)
            {
                AL.Source(source, ALSourceb.SourceRelative, true);
                AL.Source(source, ALSourcef.RolloffFactor, 0f);
            }
            return source;
        }

        //Zmiana głośności źródła (np. przytłumienie za ścianą)
        public void SetSourceVolume(int sourceId, float volume)
        {
            if (sourceId != -1)
            {
                AL.Source(sourceId, ALSourcef.Gain, volume);
            }
        }

        //Aktualizacja pozycji źródła dźwięku w przestrzeni
        public void UpdateSourcePosition(int sourceId, double x, double y)
        {
            if (sourceId != -1)
            {
                AL.Source(sourceId, ALSource3f.Position, (float)x, 0f, (float)y);
            }
        }

        //Wczytanie dźwięku jednorazowego (np. odgłos uderzenia w ścianę)
        public int LoadOneShotSound(string filePath, bool relativeToListener = false)
        {
            if (!File.Exists(filePath)) return -1;

            int buffer = AL.GenBuffer();
            int source = AL.GenSource();

            using (FileStream stream = File.OpenRead(filePath))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                reader.ReadBytes(22);
                short channels = reader.ReadInt16();
                int sampleRate = reader.ReadInt32();
                reader.ReadBytes(6);
                short bitsPerSample = reader.ReadInt16();
                reader.ReadBytes(4);
                int dataSize = reader.ReadInt32();

                byte[] audioData = reader.ReadBytes(dataSize);

                ALFormat format = ALFormat.Mono16;
                if (channels == 1 && bitsPerSample == 8) format = ALFormat.Mono8;
                else if (channels == 1 && bitsPerSample == 16) format = ALFormat.Mono16;
                else if (channels == 2 && bitsPerSample == 8) format = ALFormat.Stereo8;
                else if (channels == 2 && bitsPerSample == 16) format = ALFormat.Stereo16;

                AL.BufferData(buffer, format, audioData, sampleRate);
            }

            AL.Source(source, ALSourcei.Buffer, buffer);
            AL.Source(source, ALSourceb.Looping, false);

            //Jawne zasięgi
            AL.Source(source, ALSourcef.ReferenceDistance, 1f);
            AL.Source(source, ALSourcef.MaxDistance, DefaultMaxDistance);

            //Dźwięk sukcesu
            if (relativeToListener)
            {
                AL.Source(source, ALSourceb.SourceRelative, true);
                AL.Source(source, ALSource3f.Position, 0f, 0f, 0f);
                AL.Source(source, ALSourcef.RolloffFactor, 0f);
            }

            _sourceBuffers[source] = buffer;
            return source;
        }

        //Zatrzymanie dźwięku
        public void StopSound(int sourceId)
        {
            if (sourceId != -1)
            {
                AL.SourceStop(sourceId);
            } 
        }

        //Odtworzenie od początku, także gdy dźwięk jeszcze gra (np. kolejny krok)
        public void ReplaySound(int sourceId)
        {
            if (sourceId != -1)
            {
                AL.SourcePlay(sourceId);
            }
        }

        //Wstrzymanie dźwięku (PlaySound wznowi go od tego samego miejsca)
        public void PauseSound(int sourceId)
        {
            if (sourceId != -1)
            {
                AL.SourcePause(sourceId);
            }
        }

        //Odtworzenie dźwięku jednorazowego w podanym miejscu
        public void PlaySoundAt(int sourceId, double x, double y)
        {
            if (sourceId != -1)
            {
                AL.Source(sourceId, ALSource3f.Position, (float)x, 0f, (float)y);
                AL.SourcePlay(sourceId); 
            }
        }

        //Odtworzenie dźwięku jednorazowego albo w petli, jeśli jeszcze nie gra
        public void PlaySound(int sourceId)
        {
            if (sourceId != -1)
            {
                AL.GetSource(sourceId, ALGetSourcei.SourceState, out int state);

                if ((ALSourceState)state != ALSourceState.Playing)
                {
                    AL.SourcePlay(sourceId);
                }
            }
        }

        //Usunięcie źródła i jego bufora (np. przy wyjściu z mapy)
        public void RemoveSound(int sourceId)
        {
            if (!_sourceBuffers.TryGetValue(sourceId, out int buffer))
                return;

            AL.SourceStop(sourceId);
            AL.Source(sourceId, ALSourcei.Buffer, 0); //odpięcie bufora - inaczej OpenAL nie pozwoli go usunąć
            AL.DeleteSource(sourceId);
            AL.DeleteBuffer(buffer);

            _sourceBuffers.Remove(sourceId);
        }

        //Zwolnienie wszystkich dźwięków i zamknięcie urządzenia (przy zamykaniu programu)
        public void Dispose()
        {
            foreach (int sourceId in _sourceBuffers.Keys.ToList())
                RemoveSound(sourceId);

            if (_context != ALContext.Null)
            {
                ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(_context);
                _context = ALContext.Null;
            }

            if (_device != ALDevice.Null)
            {
                ALC.CloseDevice(_device);
                _device = ALDevice.Null;
            }
        }
    }
}