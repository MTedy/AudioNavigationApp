using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public static class SoundPropagation
    {
        public const double OccludedGain = 0.2; //głośność za ścianą
        public const double DiffractionOffset = 0.5; //o ile metrów za koniec ściany przesunąć źródło

        //Wyliczenie, jak dźwięk dociera do słuchacza
        public static SoundPath Compute(Point2D listener, Point2D source, IReadOnlyList<Wall> walls)
        {
            Wall? blockingWall = FindClosestBlockingWall(listener, source, walls);

            //Prosta droga
            if (blockingWall == null)
                return new SoundPath(source, false, 1.0);

            //Zaslonięte
            Point2D virtualPosition = FindDiffractionPoint(listener, blockingWall, walls) ?? source;

            return new SoundPath(virtualPosition, true, OccludedGain);
        }

        //Najbliższa ściana przecinająca linię słuchacz-źródło
        private static Wall? FindClosestBlockingWall(Point2D listener, Point2D source, IReadOnlyList<Wall> walls)
        {
            Wall? closestWall = null;
            double minDistance = double.MaxValue;

            foreach (var wall in walls)
            {
                if (!Geometry.SegmentsIntersect(listener, source, wall.Start, wall.End))
                    continue;

                Point2D middle = (wall.Start + wall.End) * 0.5;
                double distance = listener.DistanceTo(middle);

                if (distance < minDistance)
                {
                    minDistance = distance; 
                    closestWall = wall;
                }
            }
            return closestWall;
        }

        //Punkt za wolnym końcem
        private static Point2D? FindDiffractionPoint(Point2D listener, Wall wall, IReadOnlyList<Wall> walls)
        {
            double wallLength = wall.Start.DistanceTo(wall.End);
            if (wallLength <= 0)
                return null;

            bool isStartFree = Geometry.IsEndpointFree(wall.Start, walls, wall);
            bool isEndFree = Geometry.IsEndpointFree(wall.End, walls, wall);

            if (!isStartFree && !isEndFree)
                return null;

            //Oba wolne - bierzemy bliższy słuchaczowi; inaczej ten który jest wolny
            bool chooseStart = (isStartFree && isEndFree)
                ? listener.DistanceTo(wall.Start) < listener.DistanceTo(wall.End)
                : isStartFree;

            //Kierunek ściany
            Point2D direction = (wall.End - wall.Start) * (1.0 / wallLength);

            return chooseStart
                ? wall.Start - direction * DiffractionOffset
                : wall.End + direction * DiffractionOffset;
        }
    }
}
