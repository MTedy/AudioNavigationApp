using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public static class SoundPropagation
    {        
        public const double DiffractionOffset = 0.05; //m - punkt zgięcia drogi tuż za rogiem 
        public const double GainSmoothingTime = 0.1; //stała czasowa wygładzania głośności
        public const double MinDiffractionGain = 0.25; //głośność drogi naokoło przy zawróceniu o 180 stopni

        //Model odległości OpenAL
        public const double ReferenceDistance = 1.0; //m
        public const double MaxDistance = 40.0; //m
        public const double RolloffFactor = 0.5; //-3 dB na podwojenie odległości (zasięg Far, domyślny w obliczeniach)

        //Zasięg dźwięku (SoundRange) -> rolloff; ten sam musi dostać OpenAL, inaczej głośność skacze przy zmianie drogi
        public const double NearRolloff = 1.2;   //5 m: -17 dB, 15 m: -28 dB
        public const double MediumRolloff = 0.85; //5 m: -12 dB, 15 m: -20 dB
        public const double FarRolloff = RolloffFactor; //5 m: -7 dB, 15 m: -12 dB
        public const SoundRange DefaultRange = SoundRange.Medium; //dźwięk spoza katalogu

        public static double RolloffFor(SoundRange range)
        {
            return range switch
            {
                SoundRange.Near => NearRolloff,
                SoundRange.Far => FarRolloff,
                _ => MediumRolloff
            };
        }

        //Wyliczenie, jak dźwięk dociera do słuchacza
        public static SoundPath Compute(Point2D listener, Point2D source, IReadOnlyList<Wall> walls, double rolloff = RolloffFactor)
        {
            var (isOccluded, hasBarrier, gain) = FindBlockingWalls(listener, source, walls);
                        
            //Prosta droga
            if (!isOccluded)
                return new SoundPath(source, false, 1.0);

            //Same płoty: dźwięk z prawdziwego miejsca ale ciszej
            if (!hasBarrier)
                return new SoundPath(source, true, gain);

            //Droga przez przeszkodę
            SoundPath best = new SoundPath(source, true, gain);
            double bestLoudness = gain * DistanceGain(listener.DistanceTo(source), rolloff);

            //Drogi naokoło
            foreach (var wall in walls)
            {
                if (!wall.IsSoundBarrier)
                    continue;

                if (wall.Start.DistanceTo(wall.End) < 1e-6)
                    continue;

                Point2D? outStart = Geometry.GetCornerOutwardDirection(wall.Start, wall.End, walls, wall);
                if (outStart != null)
                    TryCorner(listener, source, wall.Start + outStart.Value * DiffractionOffset, walls, rolloff, ref best, ref bestLoudness);

                Point2D? outEnd = Geometry.GetCornerOutwardDirection(wall.End, wall.Start, walls, wall);
                if (outEnd != null)
                    TryCorner(listener, source, wall.End + outEnd.Value * DiffractionOffset, walls, rolloff, ref best, ref bestLoudness);

                //Zamknięte drzwi przepuszczają więcej niż ściana - dźwięk naprowadza na nie
                if (wall.Type == WallType.Door)
                    TryClosedDoor(listener, source, wall, walls, rolloff, ref best, ref bestLoudness);
            }
            return best;
        }

        //Płynne dochodzenie głośności
        public static double SmoothGain(double current, double target, double deltaTime, double smoothingTime = GainSmoothingTime)
        {
            if (deltaTime <= 0)
                return current;

            if (smoothingTime <= 0)
                return target;

            double factor = 1.0 - Math.Exp(-deltaTime / smoothingTime);
            return current + (target - current) * factor;
        }

        //Ile dźwięku przepuszcza przeszkoda
        public static double GetTransmissionGain(WallType type)
        {
            return type switch
            {
                WallType.Wall => 0.12, //-18 dB (zza ściany wyraźnie ciszej niż przez zamknięte drzwi)
                WallType.Fence => 0.70, //-3 dB
                WallType.Door => 0.40, //-8 dB (otwarte w ogole nie tłumią)
                _ => 0.12
            };
        }

        //Głośność wynikajaca z odległości
        public static double DistanceGain(double distance, double rolloff = RolloffFactor)
        {
            double d = Math.Clamp(distance, ReferenceDistance, MaxDistance);
            return Math.Pow(d / ReferenceDistance, -rolloff);
        }

        //Droga słuchacz - róg - źródło
        private static void TryCorner(Point2D listener, Point2D source, Point2D corner, IReadOnlyList<Wall> walls, double rolloff, ref SoundPath best, ref double bestLoudness)
        {
            double toCorner = listener.DistanceTo(corner);
            if (toCorner < 1e-6)
                return; //słuchacz stoi w rogu - kierunek nie określony

            //Oba odcinki drogi nie mogą przechodzić przez przegrodę
            var (_, firstBlocked, firstGain) = FindBlockingWalls(listener, corner, walls);
            if (firstBlocked)
                return;

            var (_, secondBlocked, secondGain) = FindBlockingWalls(corner, source, walls);
            if (secondBlocked)
                return;

            //im ostrzejszy zakręt tym ciszej
            double angle = BendAngle(listener, corner, source);
            double gain = (1.0 - (1.0 - MinDiffractionGain) * angle / 180.0) * Math.Min(firstGain, secondGain);

            double pathLength = toCorner + corner.DistanceTo(source);
            double loudness = gain * DistanceGain(pathLength, rolloff);

            if (loudness <= bestLoudness)
                return;

            //Źródło w kierunku rogu
            Point2D position = listener + (corner - listener) * (pathLength / toCorner);

            best = new SoundPath(position, true, gain);
            bestLoudness = loudness;
        }

        //Droga słuchacz - środek zamkniętych drzwi - źródło (drzwi jako "portal"); tylko gdy drzwi są między słuchaczem a źródłem
        private static void TryClosedDoor(Point2D listener, Point2D source, Wall door, IReadOnlyList<Wall> walls, double rolloff, ref SoundPath best, ref double bestLoudness)
        {
            //słuchacz i źródło po przeciwnych stronach prostej drzwi (inaczej drzwi działałyby jak lustro)
            Point2D along = door.End - door.Start;
            double listenerSide = Cross(along, listener - door.Start);
            double sourceSide = Cross(along, source - door.Start);
            if (listenerSide * sourceSide >= 0)
                return;

            Point2D middle = door.Start + along * 0.5;

            double toDoor = listener.DistanceTo(middle);
            double fromDoor = middle.DistanceTo(source);
            if (toDoor < 1e-6 || fromDoor < 1e-6)
                return; //słuchacz albo źródło w samych drzwiach - kierunek nie określony

            //Oba odcinki drogi bez innej przegrody (same drzwi pomijamy - przez nie dźwięk przechodzi)
            var (_, firstBlocked, firstGain) = FindBlockingWalls(listener, middle, walls, door);
            if (firstBlocked)
                return;

            var (_, secondBlocked, secondGain) = FindBlockingWalls(middle, source, walls, door);
            if (secondBlocked)
                return;

            //jak przy rogu: im ostrzejszy zakręt tym ciszej; przeszkody liczone jak zawsze - najmocniej tłumiąca (drzwi albo płot)
            double angle = BendAngle(listener, middle, source);
            double transmission = Math.Min(GetTransmissionGain(WallType.Door), Math.Min(firstGain, secondGain));
            double gain = (1.0 - (1.0 - MinDiffractionGain) * angle / 180.0) * transmission;

            double pathLength = toDoor + fromDoor;
            double loudness = gain * DistanceGain(pathLength, rolloff);

            if (loudness <= bestLoudness)
                return;

            //Źródło w kierunku drzwi
            Point2D position = listener + (middle - listener) * (pathLength / toDoor);

            best = new SoundPath(position, true, gain);
            bestLoudness = loudness;
        }

        //Iloczyn wektorowy 2D - znak mówi, po której stronie prostej leży punkt
        private static double Cross(Point2D a, Point2D b) => a.X * b.Y - a.Y * b.X;

        //Kąt skrętu drogi w rogu
        private static double BendAngle(Point2D listener, Point2D corner, Point2D source)
        {
            Point2D first = corner - listener;
            Point2D second = source - corner;

            double lengths = first.Length * second.Length;
            if (lengths < 1e-12)
                return 0.0; //źródło w rogu

            double cos = (first.X * second.X + first.Y * second.Y) / lengths;
            return Math.Acos(Math.Clamp(cos, -1.0, 1.0)) * 180.0 / Math.PI;
        }

        //Przeszkody na lini a - b (ignored - przeszkoda pomijana, np. drzwi, przez które idzie droga)
        private static (bool IsOccluded, bool HasBarrier, double LowestGain) FindBlockingWalls(Point2D a, Point2D b, IReadOnlyList<Wall> walls, Wall? ignored = null)
        {
            bool isOccluded = false;
            bool hasBarrier = false;            
            double lowestGain = 1.0;

            foreach (var wall in walls)
            {
                //otwarte drzwi nie zasłaniają
                if (!wall.IsSolid || wall == ignored)
                    continue;

                if (!Geometry.SegmentsIntersect(a, b, wall.Start, wall.End))
                    continue;

                isOccluded = true;

                if (wall.IsSoundBarrier)
                    hasBarrier = true;

                double gain = GetTransmissionGain(wall.Type);
                if (gain < lowestGain) 
                    lowestGain = gain;
                
            }
            return (isOccluded, hasBarrier, lowestGain);
        }        
    }
}
