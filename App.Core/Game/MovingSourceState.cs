using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    //Bieżący stan ruchomego źródła w grze
    public class MovingSourceState
    {
        public const double FadeTime = 0.75; //s - pojawianie się i znikanie na końcach przejazdu OneWay

        public MovingSource Source { get; }

        //Bieżąca pozycja na trasie
        public Point2D Position { get; private set; }

        //Obecność 0..1 w OneWay płynnie rośnie na początku przejazdu i maleje na końcu
        public double Presence {  get; private set; }

        //False w pauzie między przejazdami OneWay (źródła nie ma)
        public bool IsActive { get; private set; }

        private readonly double _routeLength; //m
        private readonly double _travelTime; //s - czas przejazdu całej trasy
        private readonly double _cycleDuration; //s - przejazd + pauza
        private readonly double _fadeTime; //s - czas pojawiania sie i znikania

        private double _cycleTime; //s - gdzie w cyklu jest teraz źródło

        public MovingSourceState(MovingSource source)
        {
            Source = source;
            _routeLength = source.RouteLength;
            _travelTime = _routeLength / source.Speed;
            _cycleDuration = source.Mode == MovementMode.OneWay ? _travelTime + source.PauseTime : _travelTime;

            //krótka trasa: pełna głośność przynajmniej w połowie
            _fadeTime = Math.Min(FadeTime, _travelTime / 2);

            Reset();
        }

        //Stan początkowy
        public void Reset()
        {
            _cycleTime = Source.StartOffset % _cycleDuration;
            UpdateState();
        }

        public void Update(double dt)
        {
            if (dt <= 0)
                return;

            _cycleTime = (_cycleTime + dt) % _cycleDuration;
            UpdateState();
        }

        //Pozycja, obecność i aktywność
        private void UpdateState()
        {
            if (Source.Mode == MovementMode.Loop)
            {
                Position = Source.PointAt(Source.Speed * _cycleTime);
                Presence = 1.0;
                IsActive = true;
                return;
            }

            //OneWay - pauza
            if (_cycleTime >= _travelTime)
            {
                Position = Source.PointAt(_routeLength);
                Presence = 0.0;
                IsActive = false;
                return;
            }

            Position = Source.PointAt(Source.Speed * _cycleTime);

            //czas do bliższego końca przejazdu
            double toEdge = Math.Min(_cycleTime, _travelTime - _cycleTime);
            Presence = Math.Clamp(toEdge / _fadeTime, 0.0, 1.0);
            IsActive = true;
        }
    }
}
