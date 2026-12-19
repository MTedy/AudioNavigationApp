using System;
using System.Collections.Generic;
using System.Linq;

namespace App.Core
{
    //Teksty komunikatów o świecie gry (do odczytania przez mowę)
    public static class EnvironmentDescriber
    {
        public const string NoGoalText = "Brak celu na tej mapie.";
        public const string GoalReachedText = "Cel osiągnięty. Naciśnij R, aby zacząć od nowa, albo Escape, aby otworzyć menu.";
        public const string DoorBlockedText = "Stoisz w drzwiach."; //Spacja przy otwartych drzwiach, gracz stoi za blisko
        public const string NothingToInteractText = "Nic w zasięgu."; //Spacja a w zasięgu nic nie ma
        public const string StartHintText = "Naciśnij F1, aby usłyszeć klawisze."; //na końcu komunikatu startowego mapy

        public const double ScanDistance = 20.0; //m - zasięg "wzroku" w 4 kierunkach i odległość, do której zgłaszamy drzwi
        public const int MaxLandmarks = 3; //tyle najbliższych punktów orientacyjnych podajemy

        private const string BorderName = "granica mapy";
        private const double EdgeProbeDistance = 0.01; //m - krótki krok próbny przy sprawdzaniu granicy pod nogami

        //4 kierunki względem gracza (kąt dodawany do Rotation, dodatni = w prawo)
        private static readonly (double Angle, string Label)[] ScanDirections =
        {
            (0, "Z przodu"), (90, "Z prawej"), (180, "Z tyłu"), (-90, "Z lewej")
        };

        //Najbliższa przeszkoda na promieniu (Wall == null dla granicy mapy)
        private record ScanHit(double Distance, string Name, Wall? Wall);

        //Klawisz C: gdzie jest cel, np. "Zegar, 12 metrów, na drugiej, za przeszkodą."
        public static string DescribeGoal(GameWorld world)
        {
            MapGoal? goal = world.Goal;

            if (goal == null)
                return NoGoalText;

            if (world.IsGoalReached)
                return GoalReachedText;

            return DescribePoint(world, goal.Name, goal.Position);
        }

        //Klawisz V: co jest wokół gracza, np.
        //"Hala. Z przodu ściana, 5 metrów. Z prawej płot, 3 metry. Z tyłu wolne. Z lewej granica mapy, 2 metry.
        // Otwarte drzwi, 4 metry, na pierwszej. Zegar, 12 metrów, na drugiej, za przeszkodą."
        public static string DescribeSurroundings(GameWorld world)
        {
            Player player = world.Player;
            var sentences = new List<string>();

            //1. strefa
            string? zone = DescribeZone(world.CurrentZone);
            if (zone != null)
                sentences.Add(zone);

            //2. najbliższa przeszkoda w 4 kierunkach
            var directionSentences = new List<string>();
            var reportedWalls = new HashSet<Wall>();
            bool anyHit = false;

            foreach (var (angle, label) in ScanDirections)
            {
                Point2D direction = DirectionFromAngle(player.Rotation + angle);
                ScanHit? hit = Scan(world, player.Position, direction);

                if (hit == null)
                {
                    directionSentences.Add($"{label} wolne.");
                    continue;
                }

                anyHit = true;
                directionSentences.Add($"{label} {hit.Name}, {SpeechFormat.Distance(hit.Distance)}.");

                if (hit.Wall != null)
                    reportedWalls.Add(hit.Wall);
            }

            if (!anyHit)
                sentences.Add("Wokół wolne.");
            else
                sentences.AddRange(directionSentences);

            //3. najbliższe widoczne drzwi, których nie trafił żaden promień (promień łatwo mija wąskie drzwi)
            string? door = DescribeNearestDoor(world, reportedWalls);
            if (door != null)
                sentences.Add(door);

            //4. najbliższe punkty orientacyjne
            var nearestLandmarks = world.Map.Landmarks
                .OrderBy(landmark => player.Position.DistanceTo(landmark.Position))
                .Take(MaxLandmarks);

            foreach (SoundLandmark landmark in nearestLandmarks)
                sentences.Add(DescribePoint(world, landmark.Name, landmark.Position));

            return string.Join(" ", sentences);
        }

        //Nazwa strefy jako zdanie
        public static string? DescribeZone(MapZone? zone)
        {
            if (zone == null || string.IsNullOrWhiteSpace(zone.Name))
                return null;

            return $"{zone.Name}.";
        }

        //Start mapy, np. "Prezentacja: Slalom i Okluzja. Hala. Naciśnij F1, aby usłyszeć klawisze."
        public static string DescribeStart(GameWorld world)
        {
            var sentences = new List<string> { $"{world.Map.MapName}." };

            string? zone = DescribeZone(world.CurrentZone);
            if (zone != null)
                sentences.Add(zone);

            sentences.Add(StartHintText);
            return string.Join(" ", sentences);
        }

        //Punkt na mapie: "{nazwa}, {odległość}, {godzina}[, za przeszkodą]."
        private static string DescribePoint(GameWorld world, string name, Point2D position)
        {
            Player player = world.Player;
            double distance = player.Position.DistanceTo(position);
            double angle = player.RelativeAngleTo(position);

            string text = $"{name}, {DistanceAndDirection(distance, angle)}";

            //linia prosta przecina ścianę, płot albo zamknięte drzwi (nie da się dojść na wprost)
            if (world.IsPathBlocked(player.Position, position))
                text += ", za przeszkodą";

            return text + ".";
        }

        //Najbliższa przeszkoda na promieniu: wszystkie ściany (też otwarte drzwi i płoty) oraz granica mapy
        private static ScanHit? Scan(GameWorld world, Point2D origin, Point2D direction)
        {
            //gracz stoi na samej granicy (start mapy przy krawędzi) - promień trafiłby ją w odległości 0 i zostałby pominięty
            if (world.IsOutsideBorders(origin + direction * EdgeProbeDistance))
                return new ScanHit(0, BorderName, null);

            ScanHit? nearest = null;

            foreach (Wall wall in world.Map.Walls)
            {
                double? distance = Geometry.RaySegmentDistance(origin, direction, ScanDistance, wall.Start, wall.End);

                if (distance != null && (nearest == null || distance.Value < nearest.Distance))
                    nearest = new ScanHit(distance.Value, WallName(wall), wall);
            }

            foreach (var (start, end) in BorderSegments(world.Map))
            {
                double? distance = Geometry.RaySegmentDistance(origin, direction, ScanDistance, start, end);

                if (distance != null && (nearest == null || distance.Value < nearest.Distance))
                    nearest = new ScanHit(distance.Value, BorderName, null);
            }

            return nearest;
        }

        //Najbliższe drzwi w zasięgu, do których środka prowadzi wolna linia (bez drzwi za ścianą w innym pomieszczeniu)
        private static string? DescribeNearestDoor(GameWorld world, HashSet<Wall> alreadyReported)
        {
            Player player = world.Player;
            Wall? nearestDoor = null;
            double nearestDistance = ScanDistance;

            foreach (Wall wall in world.Map.Walls)
            {
                if (wall.Type != WallType.Door || alreadyReported.Contains(wall))
                    continue;

                Point2D middle = Middle(wall);
                double distance = player.Position.DistanceTo(middle);

                if (distance > nearestDistance)
                    continue;

                if (world.IsPathBlocked(player.Position, middle, ignored: wall))
                    continue;

                nearestDoor = wall;
                nearestDistance = distance;
            }

            if (nearestDoor == null)
                return null;

            string name = WallName(nearestDoor);
            double angle = player.RelativeAngleTo(Middle(nearestDoor));

            return $"{char.ToUpper(name[0])}{name.Substring(1)}, {DistanceAndDirection(nearestDistance, angle)}.";
        }

        //"12 metrów, na drugiej"; tuż przy graczu bez godziny (kierunek do punktu w głowie jest przypadkowy)
        private static string DistanceAndDirection(double distance, double angle)
        {
            if (distance < SpeechFormat.NearDistance)
                return SpeechFormat.Distance(distance);

            return $"{SpeechFormat.Distance(distance)}, {SpeechFormat.ClockDirection(angle)}";
        }

        private static string WallName(Wall wall)
        {
            switch (wall.Type)
            {
                case WallType.Fence: return "płot";
                case WallType.Door: return wall.IsOpen ? "otwarte drzwi" : "zamknięte drzwi";
                default: return "ściana";
            }
        }

        //Granica mapy w miejscu, gdzie gracz dostaje bump (wsunięta o BorderMargin)
        private static (Point2D Start, Point2D End)[] BorderSegments(Map map)
        {
            double margin = GameWorld.BorderMargin;
            var topLeft = new Point2D(margin, margin);
            var topRight = new Point2D(map.Width - margin, margin);
            var bottomRight = new Point2D(map.Width - margin, map.Height - margin);
            var bottomLeft = new Point2D(margin, map.Height - margin);

            return new[] { (topLeft, topRight), (topRight, bottomRight), (bottomRight, bottomLeft), (bottomLeft, topLeft) };
        }

        private static Point2D DirectionFromAngle(double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            return new Point2D(Math.Cos(radians), Math.Sin(radians));
        }

        private static Point2D Middle(Wall wall) => (wall.Start + wall.End) * 0.5;
    }
}
