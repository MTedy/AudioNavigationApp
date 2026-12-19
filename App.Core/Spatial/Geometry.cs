using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public static class Geometry
    {
        private const double ParallelEpsilon = 2.5e-7; //0.0001 / 400 (mianownik jest iloczynem dwoch długości)
        public const double JointTolerance = 0.05; //m (1px / 20)
        private const double CollinearTolerance = 0.05; //Długość sumy kierunków, poniżej której ściany leżą w jednej linii
        private const double RayStartTolerance = 1e-6; //m - trafienie bliżej startu promienia jest pomijane

        public static bool SegmentsIntersect(Point2D a1, Point2D a2, Point2D b1, Point2D b2)
        {
            double denominator = (b2.Y - b1.Y) * (a2.X - a1.X) - (b2.X - b1.X) * (a2.Y - a1.Y);

            if (Math.Abs(denominator) < ParallelEpsilon) 
                return false;

            double ua = ((b2.X - b1.X) * (a1.Y - b1.Y) - (b2.Y - b1.Y) * (a1.X - b1.X)) / denominator;
            double ub = ((a2.X - a1.X) * (a1.Y - b1.Y) - (a2.Y - a1.Y) * (a1.X - b1.X)) / denominator;

            return ua >= 0 && ua <= 1 && ub >= 0 && ub <= 1;
        }

        //Odległość wzdłuż promienia do odcinka a-b; null = brak trafienia do maxDistance
        //direction MUSI mieć długość 1 (odległość = część promienia × maxDistance)
        //Trafienie w samym punkcie startu jest pomijane (gracz stojący na linii otwartych drzwi ma widzieć, co jest dalej)
        public static double? RaySegmentDistance(Point2D origin, Point2D direction, double maxDistance, Point2D a, Point2D b)
        {
            Point2D ray = direction * maxDistance;
            Point2D segment = b - a;
            double denominator = Cross(ray, segment);

            if (Math.Abs(denominator) < ParallelEpsilon)
                return null; //promień równoległy do odcinka

            Point2D toSegment = a - origin;
            double rayPart = Cross(toSegment, segment) / denominator;     //0..1 = część promienia
            double segmentPart = Cross(toSegment, ray) / denominator;     //0..1 = część odcinka

            if (segmentPart < 0 || segmentPart > 1 || rayPart > 1)
                return null;

            double distance = rayPart * maxDistance;

            if (distance <= RayStartTolerance)
                return null;

            return distance;
        }

        //Iloczyn wektorowy 2D (dodatni, gdy b jest "w prawo" od a w układzie z osią Y w dół)
        private static double Cross(Point2D a, Point2D b) => a.X * b.Y - a.Y * b.X;

        //Najbliższy punkt odcinka a-b do punktu p
        public static Point2D ClosestPointOnSegment(Point2D p, Point2D a, Point2D b)
        {
            Point2D ab = b - a;
            double lengthSquared = ab.X * ab.X + ab.Y * ab.Y;

            if (lengthSquared <= 0)
                return a; //odcinek o zerowej długości

            //położenie rzutu na odcinku
            double t = ((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / lengthSquared;
            t = Math.Clamp(t, 0.0, 1.0);

            return a + ab * t;
        }

        //Kierunek "na zewnątrz" rogu na końcu ściany (wolny koniec albo narożnik L)
        //Null, gdy dźwięk nie może się tu ugiąć: styk T, ściany w jenej linii, 3 lub więcej ścian w jednym punkcie
        public static Point2D? GetCornerOutwardDirection(Point2D corner, Point2D otherEnd, IReadOnlyList<Wall> allWalls, Wall currentWall)
        {
            Point2D sum = Direction(corner, otherEnd); //wzdłuż własnej ściany
            bool hasNeighbour = false;

            foreach (var wall in allWalls)
            {
                if (ReferenceEquals(wall, currentWall)) continue;

                //Płot i otwarte drzwi nie zasłaniają rogu - dźwięk przechodzi
                if (!wall.IsSoundBarrier) continue;
                
                //Odcinek zerowy (błąd w mapie) nie jest sąsiadem
                if (wall.Start.DistanceTo(wall.End) < 1e-6) continue;

                Point2D closest = ClosestPointOnSegment(corner, wall.Start, wall.End);
                if (corner.DistanceTo(closest) >= JointTolerance) continue;

                if (hasNeighbour)
                    return null; //trzecia ściana w tym samym punkcie

                hasNeighbour = true;

                //Druga ściana musi stykać się końcem (narożnik L), a nie środkiem (T)
                if (corner.DistanceTo(wall.Start) < JointTolerance)
                    sum += Direction(wall.Start, wall.End);
                else if (corner.DistanceTo(wall.End) < JointTolerance)
                    sum += Direction(wall.End, wall.Start);
                else
                    return null; //styk T
            }

            double length = sum.Length;
            if (length < CollinearTolerance)
                return null; //ściany w jednej lini

            return sum * (-1.0 / length); //przeciwne do ścian = dwusieczna do zewnątrz
        }

        //Wektor jednostkowy od punktu do punktu
        private static Point2D Direction(Point2D from, Point2D to)
        {
            double length = from.DistanceTo(to);
            return length < 1e-6 ? new Point2D(0, 0) : (to - from) * (1.0 / length);
        }
    }
}
