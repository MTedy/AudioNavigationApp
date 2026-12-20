using static System.FormattableString; //Invariant: kropka dziesiętna w komunikatach dla LLM

namespace App.Core
{
    //Sprawdzenie mapy z kreatora ponad Map.Validate: rozsądne wartości i czy da się dojść do celu
    public static class MapChecker
    {
        public const double MinSize = 5; //m - bok mapy
        public const double MaxSize = 80; //m (dalej i tak cisza - MaxDistance 40 m)
        public const double MinWallClearance = 0.4; //m - start i cel nie przy samej ścianie
        public const double MinLandmarkStartDistance = 1.0; //m - dźwięk nie "w głowie" gracza na starcie
        public const int MaxLandmarks = 10; //bezpiecznik; zalecenie 2-4 jest w prompcie
        public const double MinSpeed = 0.3, MaxSpeed = 25; //m/s - ruchome źródła
        public const double MinGoalRadius = 0.5, MaxGoalRadius = 5; //m
        private const double Cell = 0.25; //m - krok siatki szukania drogi

        //Lista błędów (pusta = mapa dobra)
        public static List<string> Check(Map map)
        {
            var errors = new List<string>();

            //najpierw podstawy - bez nich dalsze sprawdzenia nie mają sensu
            string? basic = map.Validate();
            if (basic != null)
            {
                errors.Add(basic);
                return errors;
            }

            if (map.Width < MinSize || map.Width > MaxSize || map.Height < MinSize || map.Height > MaxSize)
            {
                errors.Add(Invariant($"Wymiary mapy muszą wynosić od {MinSize} do {MaxSize} m."));
                return errors; //za duża mapa zawiesiłaby szukanie drogi
            }

            var start = new Point2D(map.PlayerStartX, map.PlayerStartY);
            int errorsBeforeStart = errors.Count;
            CheckPoint(map, start, "Start gracza", errors);
            bool startIsValid = errors.Count == errorsBeforeStart;

            foreach (SoundLandmark landmark in map.Landmarks)
            {
                if (start.DistanceTo(new Point2D(landmark.X, landmark.Y)) < MinLandmarkStartDistance)
                    errors.Add(Invariant($"Punkt dźwiękowy {landmark.Name} stoi za blisko startu gracza (min. {MinLandmarkStartDistance} m)."));
            }

            if (map.Landmarks.Count > MaxLandmarks)
                errors.Add(Invariant($"Za dużo punktów dźwiękowych ({map.Landmarks.Count}), najwyżej {MaxLandmarks}."));

            foreach (MovingSource source in map.MovingSources)
            {
                if (source.Speed < MinSpeed || source.Speed > MaxSpeed)
                    errors.Add(Invariant($"Ruchome źródło {source.Name}: prędkość od {MinSpeed} do {MaxSpeed} m/s."));

                string? crossing = FindRouteCrossing(map, source);
                if (crossing != null)
                    errors.Add(Invariant($"Trasa ruchomego źródła {source.Name}: {crossing} przecina ścianę, płot albo drzwi (pieszy idzie chodnikiem, samochód jezdnią)."));
            }

            bool goalIsValid = false;
            if (map.Goal != null)
            {
                if (map.Goal.Radius < MinGoalRadius || map.Goal.Radius > MaxGoalRadius)
                    errors.Add(Invariant($"Promień celu od {MinGoalRadius} do {MaxGoalRadius} m."));

                int errorsBeforeGoal = errors.Count;
                CheckPoint(map, map.Goal.Position, $"Cel {map.Goal.Name}", errors);
                goalIsValid = errors.Count == errorsBeforeGoal;
            }

            //droga liczona tylko z poprawnego startu (start w ścianie dałby mylące błędy); pozostałe błędy nie przeszkadzają -
            //LLM dostaje wszystkie naraz
            if (startIsValid)
            {
                bool[,] reachable = FindReachable(map);

                if (goalIsValid && !IsGoalReachable(map, reachable))
                    errors.Add(Invariant($"Do celu {map.Goal!.Name} nie da się dojść ze startu (zamknięty obszar bez drzwi lub przerwy)."));

                HashSet<MapZone> enterable = FindEnterableZones(map, reachable);
                foreach (MapZone zone in map.Zones)
                {
                    if (!enterable.Contains(zone))
                        errors.Add(Invariant($"Do strefy {zone.Name} nie da się wejść ze startu – dodaj drzwi w jej ścianie albo przerwę w płocie."));
                }
            }

            return errors;
        }

        //Punkt w mapie, poza pasem przy granicy i nie przy samej ścianie
        private static void CheckPoint(Map map, Point2D point, string name, List<string> errors)
        {
            if (IsOutsideBorders(map, point))
            {
                errors.Add(Invariant($"{name} ({point.X}, {point.Y}) leży za blisko granicy mapy (min. {GameWorld.BorderMargin} m)."));
                return;
            }

            foreach (Wall wall in map.Walls)
            {
                double distance = point.DistanceTo(Geometry.ClosestPointOnSegment(point, wall.Start, wall.End));
                if (distance < MinWallClearance)
                {
                    errors.Add(Invariant($"{name} ({point.X}, {point.Y}) leży za blisko ściany (min. {MinWallClearance} m)."));
                    return;
                }
            }
        }

        //Węzeł siatki (środek kratki 0,25 m - żaden nie leży na ścianie, bo ściany są na siatce 0,5 m)
        private static Point2D NodeAt(int column, int row) => new(Cell / 2 + column * Cell, Cell / 2 + row * Cell);

        //Szukanie drogi wszerz po siatce 0,25 m: wszystkie węzły, do których gracz dojdzie ze startu
        //Drzwi (także zamknięte) da się przejść - gracz je otworzy
        private static bool[,] FindReachable(Map map)
        {
            var start = new Point2D(map.PlayerStartX, map.PlayerStartY);
            int columns = (int)(map.Width / Cell);
            int rows = (int)(map.Height / Cell);
            var visited = new bool[columns, rows];
            var queue = new Queue<(int Column, int Row)>();

            //węzły wokół startu, do których gracz dojdzie wprost
            int startColumn = (int)(start.X / Cell);
            int startRow = (int)(start.Y / Cell);
            for (int column = startColumn - 1; column <= startColumn + 1; column++)
            {
                for (int row = startRow - 1; row <= startRow + 1; row++)
                {
                    if (column < 0 || row < 0 || column >= columns || row >= rows)
                        continue;

                    Point2D node = NodeAt(column, row);
                    if (!IsOutsideBorders(map, node) && !IsBlocked(map, start, node))
                    {
                        visited[column, row] = true;
                        queue.Enqueue((column, row));
                    }
                }
            }

            (int, int)[] moves = { (1, 0), (-1, 0), (0, 1), (0, -1) };

            while (queue.Count > 0)
            {
                var (column, row) = queue.Dequeue();
                Point2D node = NodeAt(column, row);

                foreach (var (dc, dr) in moves)
                {
                    int nextColumn = column + dc;
                    int nextRow = row + dr;
                    if (nextColumn < 0 || nextRow < 0 || nextColumn >= columns || nextRow >= rows || visited[nextColumn, nextRow])
                        continue;

                    Point2D next = NodeAt(nextColumn, nextRow);
                    if (IsOutsideBorders(map, next) || IsBlocked(map, node, next))
                        continue;

                    visited[nextColumn, nextRow] = true;
                    queue.Enqueue((nextColumn, nextRow));
                }
            }

            return visited;
        }

        //Cel zaliczony jak w grze: osiągalny węzeł w promieniu celu i bez ściany pomiędzy
        private static bool IsGoalReachable(Map map, bool[,] reachable)
        {
            MapGoal goal = map.Goal!;
            for (int column = 0; column < reachable.GetLength(0); column++)
            {
                for (int row = 0; row < reachable.GetLength(1); row++)
                {
                    Point2D node = NodeAt(column, row);
                    if (reachable[column, row] && node.DistanceTo(goal.Position) <= goal.Radius && !IsBlocked(map, node, goal.Position))
                        return true;
                }
            }
            return false;
        }

        //Strefy, do których gracz wejdzie: każdy osiągalny węzeł należy do pierwszej pasującej strefy (jak w grze);
        //strefa całkowicie przykryta wcześniejszymi albo zamurowana nie trafi do zbioru
        private static HashSet<MapZone> FindEnterableZones(Map map, bool[,] reachable)
        {
            var enterable = new HashSet<MapZone>();
            for (int column = 0; column < reachable.GetLength(0); column++)
            {
                for (int row = 0; row < reachable.GetLength(1); row++)
                {
                    if (!reachable[column, row])
                        continue;

                    Point2D node = NodeAt(column, row);
                    MapZone? zone = map.Zones.FirstOrDefault(z => z.Areas.Any(area => area.Contains(node)));
                    if (zone != null)
                        enterable.Add(zone);
                }
            }
            return enterable;
        }

        //Opis pierwszego odcinka trasy, który przecina ścianę, płot albo drzwi; null = trasa czysta
        //Przy Loop liczy się też odcinek powrotny z ostatniego punktu do pierwszego
        private static string? FindRouteCrossing(Map map, MovingSource source)
        {
            List<Point2D> points = source.Waypoints;
            int segments = source.Mode == MovementMode.Loop && points.Count > 2 ? points.Count : points.Count - 1;

            for (int i = 0; i < segments; i++)
            {
                Point2D from = points[i];
                Point2D to = points[(i + 1) % points.Count];
                if (map.Walls.Any(wall => Geometry.SegmentsIntersect(from, to, wall.Start, wall.End)))
                {
                    string segment = Invariant($"odcinek od ({from.X}, {from.Y}) do ({to.X}, {to.Y})");
                    return i == points.Count - 1 ? segment + " (powrotny do pierwszego punktu, bo Mode Loop)" : segment;
                }
            }
            return null;
        }

        //Czy odcinek przecina ścianę albo płot (drzwi się nie liczą)
        private static bool IsBlocked(Map map, Point2D from, Point2D to)
        {
            foreach (Wall wall in map.Walls)
            {
                if (wall.Type != WallType.Door && Geometry.SegmentsIntersect(from, to, wall.Start, wall.End))
                    return true;
            }
            return false;
        }

        //Jak GameWorld.IsOutsideBorders, ale bez tworzenia świata
        private static bool IsOutsideBorders(Map map, Point2D point)
        {
            double margin = GameWorld.BorderMargin;
            return point.X < margin || point.X > map.Width - margin || point.Y < margin || point.Y > map.Height - margin;
        }
    }
}
