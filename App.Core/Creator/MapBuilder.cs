using static System.FormattableString; //Invariant: kropka dziesiętna w komunikatach dla LLM

namespace App.Core
{
    //Zamiana mapy od LLM na zwykłą mapę gry:
    //ściany na siatkę 0,5 m (końce same się schodzą), rozcięcie ścian w miejscu drzwi, nazwy plików dokładnie jak w katalogu
    public static class MapBuilder
    {
        public const double Grid = 0.5; //m - siatka ścian, drzwi, stref i wymiarów mapy
        public const double MinDoorWidth = 1.0; //m
        public const double MaxDoorWidth = 2.5; //m
        private const double OnWallTolerance = 0.01; //m - koniec drzwi leży na ścianie
        public const double MaxBorderGap = 1.0; //m - wolny koniec ściany tak blisko granicy mapy jest do niej dociągany
        public const double MaxWallGap = 0.5; //m - ... do innej ściany (większa przerwa może być celowym przejściem)

        //Mapa albo null; błędy dopisywane do errors (wszystkie naraz, żeby LLM poprawił je w jednej próbie)
        public static Map? Build(GeneratedMap generated, SoundCatalog catalog, List<string> errors)
        {
            int errorCount = errors.Count;

            var map = new Map
            {
                MapName = string.IsNullOrWhiteSpace(generated.MapName) ? "Nowa mapa" : generated.MapName.Trim(),
                Width = Snap(generated.Width),
                Height = Snap(generated.Height),
                //punkty (start, cel, źródła) bez siatki - mają stać tam, gdzie je postawiono
                PlayerStartX = generated.PlayerStartX,
                PlayerStartY = generated.PlayerStartY,
                Goal = generated.Goal
            };

            AddWalls(map, generated.Walls, errors);
            MergeWalls(map);
            ExtendWallEnds(map);
            AddDoors(map, generated.Doors, errors);
            CheckDoorOpenings(map, errors);
            AddLandmarks(map, generated.Landmarks, catalog, errors);
            AddZones(map, generated.Zones, catalog, errors);
            AddMovingSources(map, generated.MovingSources, catalog, errors);

            return errors.Count == errorCount ? map : null;
        }

        //Zaokrąglenie do siatki
        public static double Snap(double value)
        {
            return Math.Round(value / Grid, MidpointRounding.AwayFromZero) * Grid;
        }

        private static Point2D Snap(Point2D point) => new(Snap(point.X), Snap(point.Y));

        //Ściany i płoty: siatka, bez odcinków zerowych i powtórzonych
        private static void AddWalls(Map map, List<Wall>? walls, List<string> errors)
        {
            if (walls == null)
                return;

            foreach (Wall? wall in walls)
            {
                if (wall == null)
                    continue;

                if (wall.Type == WallType.Door)
                {
                    errors.Add("Drzwi podawaj w liście Doors, a nie w Walls.");
                    continue;
                }

                Point2D start = Snap(wall.Start);
                Point2D end = Snap(wall.End);

                if (start == end)
                    continue; //odcinek zerowy po zaokrągleniu

                if (map.Walls.Any(w => SameSegment(w, start, end)))
                    continue; //powtórzona ściana

                map.Walls.Add(new Wall { StartX = start.X, StartY = start.Y, EndX = end.X, EndY = end.Y, Type = wall.Type });
            }
        }

        //Scalenie ścian tego samego typu leżących w jednej linii, które na siebie nachodzą albo się stykają
        //(np. wspólna ściana dwóch pokoi wpisana dwa razy) - inaczej drzwi rozcięłyby tylko jedną z nich
        //Tylko poziome i pionowe; ukośne zostają jak są
        private static void MergeWalls(Map map)
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < map.Walls.Count && !merged; i++)
                {
                    for (int j = i + 1; j < map.Walls.Count && !merged; j++)
                    {
                        Wall? union = Union(map.Walls[i], map.Walls[j]);
                        if (union != null)
                        {
                            map.Walls[i] = union;
                            map.Walls.RemoveAt(j);
                            merged = true; //od nowa, bo nowa ściana może dosięgnąć kolejnej
                        }
                    }
                }
            }
        }

        //Suma dwóch ścian w jednej linii albo null
        //Dociąga wolne końce ścian do granicy mapy albo innej ściany, żeby nie zostały wąskie szczeliny
        //(LLM często kończy ścianę wewnętrzną tuż przed granicą; wtedy pokój da się obejść)
        private static void ExtendWallEnds(Map map)
        {
            var keepClear = new List<Point2D> { new(map.PlayerStartX, map.PlayerStartY) };
            if (map.Goal != null)
                keepClear.Add(map.Goal.Position);

            for (int i = 0; i < map.Walls.Count; i++)
            {
                Wall wall = map.Walls[i];
                Point2D start = ExtendEnd(map, wall, wall.Start, wall.End, keepClear);
                Point2D end = ExtendEnd(map, wall, wall.End, wall.Start, keepClear);
                map.Walls[i] = new Wall { StartX = start.X, StartY = start.Y, EndX = end.X, EndY = end.Y, Type = wall.Type };
            }

            MergeWalls(map); //przedłużona ściana może dotknąć współliniowej
        }

        //Nowe położenie końca "end" (drugi koniec ściany to "other")
        private static Point2D ExtendEnd(Map map, Wall wall, Point2D end, Point2D other, List<Point2D> keepClear)
        {
            bool horizontal = wall.StartY == wall.EndY;
            bool vertical = wall.StartX == wall.EndX;
            if (horizontal == vertical)
                return end; //skośna (albo zerowa) - nie ruszamy

            if (IsOnBorder(map, end) || map.Walls.Any(w => w != wall && IsOnSegment(end, w)))
                return end; //koniec już domknięty

            var direction = horizontal ? new Point2D(Math.Sign(end.X - other.X), 0) : new Point2D(0, Math.Sign(end.Y - other.Y));

            //najbliższa ściana na przedłużeniu (równoległe pomija RaySegmentDistance)
            double? toWall = null;
            foreach (Wall target in map.Walls)
            {
                if (target == wall)
                    continue;
                double? distance = Geometry.RaySegmentDistance(end, direction, MaxBorderGap, target.Start, target.End);
                if (distance != null && (toWall == null || distance < toWall))
                    toWall = distance;
            }

            double toBorder = horizontal
                ? (direction.X > 0 ? map.Width - end.X : end.X)
                : (direction.Y > 0 ? map.Height - end.Y : end.Y);

            double gap;
            if (toWall != null && toWall < toBorder)
            {
                if (toWall > MaxWallGap)
                    return end; //przed granicą jest ściana, ale za daleko - to może być przejście
                gap = toWall.Value;
            }
            else if (toBorder <= MaxBorderGap)
                gap = toBorder;
            else
                return end;

            Point2D newEnd = end + direction * gap;

            //nie przedłużamy na współliniową ścianę (np. przerwa w płocie) ani pod sam start lub cel
            if (map.Walls.Any(w => w != wall && Overlaps(w, end, newEnd)))
                return end;
            if (keepClear.Any(p => p.DistanceTo(Geometry.ClosestPointOnSegment(p, end, newEnd)) < MapChecker.MinWallClearance))
                return end;

            return newEnd;
        }

        private static bool IsOnBorder(Map map, Point2D point)
        {
            return point.X <= OnWallTolerance || point.Y <= OnWallTolerance
                || point.X >= map.Width - OnWallTolerance || point.Y >= map.Height - OnWallTolerance;
        }

        //Czy ściana leży na tej samej prostej co odcinek a-b i zachodzi na niego (więcej niż stykiem)
        private static bool Overlaps(Wall wall, Point2D a, Point2D b)
        {
            if (a.Y == b.Y && wall.StartY == a.Y && wall.EndY == a.Y)
                return Math.Min(Math.Max(wall.StartX, wall.EndX), Math.Max(a.X, b.X)) - Math.Max(Math.Min(wall.StartX, wall.EndX), Math.Min(a.X, b.X)) > OnWallTolerance;
            if (a.X == b.X && wall.StartX == a.X && wall.EndX == a.X)
                return Math.Min(Math.Max(wall.StartY, wall.EndY), Math.Max(a.Y, b.Y)) - Math.Max(Math.Min(wall.StartY, wall.EndY), Math.Min(a.Y, b.Y)) > OnWallTolerance;
            return false;
        }

        private static Wall? Union(Wall first, Wall second)
        {
            if (first.Type != second.Type)
                return null;

            bool horizontal = first.StartY == first.EndY && second.StartY == second.EndY && first.StartY == second.StartY;
            bool vertical = first.StartX == first.EndX && second.StartX == second.EndX && first.StartX == second.StartX;
            if (!horizontal && !vertical)
                return null;

            //przedziały wzdłuż linii
            double firstMin = horizontal ? Math.Min(first.StartX, first.EndX) : Math.Min(first.StartY, first.EndY);
            double firstMax = horizontal ? Math.Max(first.StartX, first.EndX) : Math.Max(first.StartY, first.EndY);
            double secondMin = horizontal ? Math.Min(second.StartX, second.EndX) : Math.Min(second.StartY, second.EndY);
            double secondMax = horizontal ? Math.Max(second.StartX, second.EndX) : Math.Max(second.StartY, second.EndY);

            if (Math.Max(firstMin, secondMin) > Math.Min(firstMax, secondMax))
                return null; //przerwa między nimi

            double min = Math.Min(firstMin, secondMin);
            double max = Math.Max(firstMax, secondMax);
            return horizontal
                ? new Wall { StartX = min, StartY = first.StartY, EndX = max, EndY = first.StartY, Type = first.Type }
                : new Wall { StartX = first.StartX, StartY = min, EndX = first.StartX, EndY = max, Type = first.Type };
        }

        //Drzwi: znalezienie ściany, na której leżą, i rozcięcie jej na: ściana - drzwi - ściana
        private static void AddDoors(Map map, List<GeneratedDoor>? doors, List<string> errors)
        {
            if (doors == null)
                return;

            foreach (GeneratedDoor? door in doors)
            {
                if (door == null)
                    continue;

                Point2D a = Snap(new Point2D(door.StartX, door.StartY));
                Point2D b = Snap(new Point2D(door.EndX, door.EndY));
                double width = a.DistanceTo(b);
                string name = Invariant($"Drzwi ({a.X}, {a.Y}) - ({b.X}, {b.Y})");

                if (width < MinDoorWidth || width > MaxDoorWidth)
                {
                    errors.Add(Invariant($"{name}: szerokość drzwi musi wynosić od {MinDoorWidth} do {MaxDoorWidth} m."));
                    continue;
                }

                //szukamy wśród już pociętych ścian - kilka drzwi na jednej ścianie
                Wall? wall = map.Walls.FirstOrDefault(w => w.Type == WallType.Wall && IsOnSegment(a, w) && IsOnSegment(b, w));
                if (wall == null)
                {
                    bool onFence = map.Walls.Any(w => w.Type == WallType.Fence && IsOnSegment(a, w) && IsOnSegment(b, w));
                    errors.Add(onFence
                        ? $"{name}: drzwi mogą leżeć tylko na ścianie (Wall); w płocie zrób przerwę."
                        : $"{name}: drzwi nie leżą na żadnej ścianie (Wall) albo nachodzą na inne drzwi.");
                    continue;
                }

                SplitWall(map, wall, a, b, door.IsOpen);
            }
        }

        //Zamiana ściany na kawałki: [początek - drzwi], drzwi, [drzwi - koniec] (bez kawałków zerowych, gdy drzwi są w rogu)
        private static void SplitWall(Map map, Wall wall, Point2D a, Point2D b, bool isOpen)
        {
            //drzwi w tym samym kierunku co ściana
            if (wall.Start.DistanceTo(a) > wall.Start.DistanceTo(b))
                (a, b) = (b, a);

            int index = map.Walls.IndexOf(wall);
            map.Walls.RemoveAt(index);

            var pieces = new List<Wall>();
            if (wall.Start != a)
                pieces.Add(new Wall { StartX = wall.StartX, StartY = wall.StartY, EndX = a.X, EndY = a.Y, Type = WallType.Wall });
            pieces.Add(new Wall { StartX = a.X, StartY = a.Y, EndX = b.X, EndY = b.Y, Type = WallType.Door, IsOpen = isOpen });
            if (b != wall.End)
                pieces.Add(new Wall { StartX = b.X, StartY = b.Y, EndX = wall.EndX, EndY = wall.EndY, Type = WallType.Wall });

            map.Walls.InsertRange(index, pieces);
        }

        //W świetle drzwi nie może być innej ściany ani płotu (np. ściana działowa dochodząca do środka progu)
        private static void CheckDoorOpenings(Map map, List<string> errors)
        {
            const double inset = 0.05; //m - styk na końcach drzwi jest dozwolony

            foreach (Wall door in map.Walls.Where(w => w.Type == WallType.Door))
            {
                Point2D direction = (door.End - door.Start) * (1 / door.Start.DistanceTo(door.End));
                Point2D a = door.Start + direction * inset;
                Point2D b = door.End - direction * inset;

                if (map.Walls.Any(w => !ReferenceEquals(w, door) && Geometry.SegmentsIntersect(a, b, w.Start, w.End)))
                    errors.Add(Invariant($"Drzwi ({door.StartX}, {door.StartY}) - ({door.EndX}, {door.EndY}): w przejściu stoi inna ściana."));
            }
        }

        private static void AddLandmarks(Map map, List<SoundLandmark>? landmarks, SoundCatalog catalog, List<string> errors)
        {
            if (landmarks == null)
                return;

            foreach (SoundLandmark? landmark in landmarks)
            {
                if (landmark == null)
                    continue;

                string? file = CatalogFile(landmark.AudioFile, SoundRole.Landmark, landmark.Name, catalog, errors);
                if (file != null)
                    map.Landmarks.Add(new SoundLandmark { Name = landmark.Name, X = landmark.X, Y = landmark.Y, AudioFile = file });
            }
        }

        private static void AddZones(Map map, List<MapZone>? zones, SoundCatalog catalog, List<string> errors)
        {
            if (zones == null)
                return;

            foreach (MapZone? zone in zones)
            {
                if (zone == null)
                    continue;

                //strefa bez tła = cisza, dozwolone
                string? ambient = null;
                if (!string.IsNullOrWhiteSpace(zone.AmbientFile))
                {
                    ambient = CatalogFile(zone.AmbientFile, SoundRole.Ambient, zone.Name, catalog, errors);
                    if (ambient == null)
                        continue;
                }

                var areas = (zone.Areas ?? new List<ZoneArea>())
                    .Where(area => area != null)
                    .Select(area => new ZoneArea { X = Snap(area.X), Y = Snap(area.Y), Width = Snap(area.Width), Height = Snap(area.Height) })
                    .ToList();

                map.Zones.Add(new MapZone { Name = zone.Name, AmbientFile = ambient, Areas = areas });
            }
        }

        private static void AddMovingSources(Map map, List<MovingSource>? sources, SoundCatalog catalog, List<string> errors)
        {
            if (sources == null)
                return;

            foreach (MovingSource? source in sources)
            {
                if (source == null)
                    continue;

                string? file = CatalogFile(source.AudioFile, SoundRole.Moving, source.Name, catalog, errors);
                if (file == null)
                    continue;

                source.AudioFile = file;
                source.Waypoints ??= new List<Point2D>();
                map.MovingSources.Add(source);
            }
        }

        //Nazwa pliku dokładnie jak w katalogu; null = nieznany plik albo zła rola (błąd dopisany)
        private static string? CatalogFile(string? file, SoundRole role, string? owner, SoundCatalog catalog, List<string> errors)
        {
            SoundInfo? sound = catalog.Find(file ?? string.Empty);

            if (sound == null)
            {
                errors.Add(Invariant($"{owner}: nieznany plik dźwięku \"{file}\" - użyj pliku z listy."));
                return null;
            }

            if (sound.Role != role)
            {
                errors.Add(Invariant($"{owner}: plik \"{sound.File}\" ma rolę {sound.Role}, a tu potrzebna jest rola {role}."));
                return null;
            }

            return sound.File;
        }

        private static bool SameSegment(Wall wall, Point2D start, Point2D end)
        {
            return (wall.Start == start && wall.End == end) || (wall.Start == end && wall.End == start);
        }

        private static bool IsOnSegment(Point2D point, Wall wall)
        {
            return point.DistanceTo(Geometry.ClosestPointOnSegment(point, wall.Start, wall.End)) <= OnWallTolerance;
        }
    }
}
