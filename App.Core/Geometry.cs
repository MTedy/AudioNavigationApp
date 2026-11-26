using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public static class Geometry
    {
        private const double ParallelEpsilon = 2.5e-7; //0.0001 / 400 (mianownik jest iloczynem dwoch długości)
        private const double JointTolerance = 0.05; //m (1px / 20)

        public static bool SegmentsIntersect(Point2D a1, Point2D a2, Point2D b1, Point2D b2)
        {
            double denominator = (b2.Y - b1.Y) * (a2.X - a1.X) - (b2.X - b1.X) * (a2.Y - a1.Y);

            if (Math.Abs(denominator) < ParallelEpsilon) 
                return false;

            double ua = ((b2.X - b1.X) * (a1.Y - b1.Y) - (b2.Y - b1.Y) * (a1.X - b1.X)) / denominator;
            double ub = ((a2.X - a1.X) * (a1.Y - b1.Y) - (a2.Y - a1.Y) * (a1.X - b1.X)) / denominator;

            return ua >= 0 && ua <= 1 && ub >= 0 && ub <= 1;
        }

        //Test czy koniec ściany nie wbija się w inną ścianę
        public static bool IsEndpointFree(Point2D point, IReadOnlyList<Wall> allWalls, Wall currentWall)
        {
            foreach (var wall in allWalls)
            {
                if (ReferenceEquals(wall, currentWall)) continue;

                double distToStart = point.DistanceTo(wall.Start);
                double distToEnd = point.DistanceTo(wall.End);

                if (distToStart < JointTolerance || distToEnd < JointTolerance)
                    continue; //Narożnik L

                double wallLength = wall.Start.DistanceTo(wall.End);

                if (Math.Abs(distToStart + distToEnd - wallLength) < JointTolerance)
                    return false; //Ściany w T
            }
            return true; //wolne
        }
    }
}
