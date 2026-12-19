using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public class GameWorld
    {
        //Prędkości 
        public const double TurnSpeed = 90.0; //stopnie per sekunda
        public const double MaxDeltaTime = 0.05; //maks. krok czasu
        public const double BorderMargin = 0.5; //odstęp gracza od granicy mapy

        //Klawisz akcji (drzwi)
        public const double InteractRange = 1.0; //m - zasięg ręki
        public const double InteractAngle = 45.0; //stopnie - ile w bok od kierunku patrzenia
        public const double MinCloseDistance = 0.3; //m - poniżej wartości nie da się zamknąć drzwi
        private const double DoorEdgeInset = 0.05; //m - test przeszkody

        //Kroki: pierwszy po połowie długości kroku od startu (bez długiej ciszy na początku mapy)
        private const double FirstStepFraction = 0.5;

        public GameSettings Settings { get; }

        public Map Map { get; }
        public Player Player { get; }

        //Cel mapy
        public MapGoal? Goal => Map.Goal;

        //Czy w ostatniej klatce ruch zablokowała ściana
        public bool IsBlocked { get; private set; }

        //True w tej klatce kiedy gracz uderzył w ścianę
        public bool JustBumped { get; private set; }

        //Kierunek ruchu, który zablokowała ściana lub granica mapy
        public Point2D BumpDirection { get; private set; }

        //Czy gracz doszedł do celu
        public bool IsGoalReached { get; private set; }

        //True w klatce, w której gracz doszedl do celu
        public bool JustReachedGoal { get; private set; }

        //Strefa w której stoi gracz
        public MapZone? CurrentZone { get; private set; }

        //True w klatce w ktorej gracz wszedł do inne strefy
        public bool JustChangedZone { get; private set; }

        //True w klatce, w której gracz przeszedł kolejną długość kroku (dźwięk kroku)
        public bool JustStepped { get; private set; }

        //Droga przebyta od ostatniego kroku (nie zerowana przy postoju - liczba kroków zgadza się z przebytymi metrami)
        private double _stepDistance;

        //Ruchome źródła (bieżąca pozycja, obecność)
        public List<MovingSourceState> MovingSources { get; } = new List<MovingSourceState>();

        //Stan drzwi z pliku mapy
        private readonly List<(Wall Door, bool IsOpen)> _initialDoors = new();

        public GameWorld(Map map, GameSettings? settings = null)
        {
            Map = map;
            Settings = settings ?? new GameSettings();
            Settings.Normalize(); //np. zerowa długość kroku zawiesiłaby liczenie kroków
            Map.Walls ??= new List<Wall>();
            Map.Landmarks ??= new List<SoundLandmark>();
            Map.Zones ??= new List<MapZone>();
            Map.MovingSources ??= new List<MovingSource>();

            foreach (var source in Map.MovingSources)
                MovingSources.Add(new MovingSourceState(source));
            
            //zapamietanie stanu drzwi
            foreach (var wall in Map.Walls)
            {
                if (wall.Type == WallType.Door)
                    _initialDoors.Add((wall, wall.IsOpen));
            }

            Player = new Player();
            Reset();
        }

        //Ustawienie gracza na starcie i wyzerowanie stanu gry
        public void Reset()
        {
            Player.X = Map.PlayerStartX;
            Player.Y = Map.PlayerStartY;
            Player.Rotation = 0;
            ClampToBorders();

            IsBlocked = false;
            JustBumped = false;
            BumpDirection = default;
            IsGoalReached = false;
            JustReachedGoal = false;
            JustChangedZone = false;
            JustStepped = false;
            _stepDistance = Settings.StepLength * FirstStepFraction;
            CurrentZone = FindZone(Player.Position);

            foreach (var (door, isOpen) in _initialDoors)
                door.IsOpen = isOpen;

            foreach (var moving in MovingSources)
                moving.Reset();
        }

        //Jeden krok symulacji
        public void Update(double deltaTime, MovementInput input)
        {
            JustBumped = false;
            JustReachedGoal = false;
            JustChangedZone = false;
            JustStepped = false;
            BumpDirection = default;

            //Po dojściu do celu gracz stoi do restartu
            if (IsGoalReached) return;

            double dt = Math.Clamp(deltaTime, 0.0, MaxDeltaTime);

            //Źródła ruszają się niezaleźnie od gracza
            foreach (var moving in MovingSources)
                moving.Update(dt);

            UpdateRotation(dt, input);
            UpdatePosition(dt, input);
            MapZone? previousZone = CurrentZone;
            CurrentZone = FindZone(Player.Position);
            JustChangedZone = CurrentZone != previousZone;
            CheckGoal();
        }

        private void UpdateRotation(double dt, MovementInput input)
        {
            if (input.TurnLeft) Player.Rotation -= TurnSpeed * dt;
            if (input.TurnRight) Player.Rotation += TurnSpeed * dt;

            //kąt w zakresie [0, 360]
            Player.Rotation = (Player.Rotation % 360.0 + 360.0) % 360.0;
        }

        private void UpdatePosition(double dt, MovementInput input)
        {
            double radians = Player.Rotation * Math.PI / 180.0;

            Point2D forward = new(Math.Cos(radians), Math.Sin(radians));
            Point2D right = new(-forward.Y, forward.X); //forward obrócony o 90stopni w prawo

            Point2D move = new(0, 0);
            if (input.Forward) move += forward;
            if (input.Backward) move -= forward;
            if (input.StrafeRight) move += right;
            if (input.StrafeLeft) move -= right;

            //Brak ruchu (puszczone klawisze lub np. W + S na raz)
            if (move == default)
            {
                IsBlocked = false;                
                return;
            }

            //normalizacja po skosie (np W + D) tak samo szybko jak prosto
            move = move * (1.0 / move.Length);

            Point2D from = new(Player.X, Player.Y);
            Point2D to = from + move * (Settings.MoveSpeed * dt);

            bool blocked = IsOutsideBorders(to) || IsPathBlocked(from, to);
            JustBumped = blocked && !IsBlocked;
            IsBlocked = blocked;

            BumpDirection = blocked ? move : default;

            if (!blocked)
            {
                Player.X = to.X;
                Player.Y = to.Y;
                AddStepDistance(from.DistanceTo(to)); //faktycznie przebyta droga (przy bumpie 0)
            }
        }

        //Kolejny krok po przejściu długości kroku
        private void AddStepDistance(double distance)
        {
            _stepDistance += distance;

            if (_stepDistance >= Settings.StepLength)
            {
                JustStepped = true;
                _stepDistance %= Settings.StepLength; //reszta przechodzi na następny krok
            }
        }

        //Klawisz akcji(drzwi)
        public InteractionResult Interact()
        {
            //Po dojściu do celu gracz stoi do restartu
            if (IsGoalReached)
                return new InteractionResult(InteractionStatus.None, default);

            Point2D position = Player.Position;
            Wall? nearestDoor = null;
            Point2D nearestPoint = default;
            double nearestDistance = double.MaxValue;

            foreach (var wall in Map.Walls)
            {
                if (wall.Type != WallType.Door)
                    continue;

                Point2D closest = Geometry.ClosestPointOnSegment(position, wall.Start, wall.End);
                double distance = position.DistanceTo(closest);

                if (distance > InteractRange || distance >= nearestDistance)
                    continue;

                if (!IsInFront(wall, closest, distance))
                    continue;

                if (IsDoorHidden(wall, closest))
                    continue;

                nearestDoor = wall;
                nearestPoint = closest;
                nearestDistance = distance;
            }

            if (nearestDoor == null)
                return new InteractionResult(InteractionStatus.None, default);

            //Zamknięcie drzwi, w których stoi gracz może go uwięzić
            if (nearestDoor.IsOpen && nearestDistance < MinCloseDistance)
                return new InteractionResult(InteractionStatus.Blocked, nearestPoint);

            nearestDoor.IsOpen = !nearestDoor.IsOpen;

            InteractionStatus status = nearestDoor.IsOpen ? InteractionStatus.Opened : InteractionStatus.Closed;
            return new InteractionResult(status, nearestPoint);
        }

        //Czy drzwi są przed graczem
        private bool IsInFront(Wall door, Point2D closest, double distance)
        {
            //gracz stoi na lini drzwi
            if (distance < 1e-6)
                return true;

            if (Math.Abs(Player.RelativeAngleTo(closest)) <= InteractAngle)
                return true;

            Point2D sightEnd = Player.Position + Player.Forward * InteractRange;
            return Geometry.SegmentsIntersect(Player.Position, sightEnd, door.Start, door.End);
        }

        //Czy między graczem a drzwiami stoi inna przeszkoda
        private bool IsDoorHidden(Wall door, Point2D closest)
        {
            Point2D position = Player.Position;

            Point2D middle = (door.Start + door.End) * 0.5;
            Point2D target = MoveTowards(closest, middle, DoorEdgeInset);

            return IsPathBlocked(position, target, ignored: door);
        }

        //Przesunięcie punktu o podaną odległość
        private static Point2D MoveTowards(Point2D from, Point2D to, double step)
        {
            double distance = from.DistanceTo(to);
            if (distance <= step)
                return to;

            return from + (to - from) * (step / distance);
        }

        //Czy odcinek ruchu przecina ścianę
        public bool IsPathBlocked(Point2D from, Point2D to, Wall? ignored = null)
        {
            foreach (var wall in Map.Walls)
            {
                if (ReferenceEquals(wall, ignored))
                    continue;

                //przez otwate drzwi można przejść
                if (!wall.IsSolid)
                    continue;

                if (Geometry.SegmentsIntersect(from, to, wall.Start, wall.End))
                    return true;
            }
            return false;
        }

        //Cel zaliczony (promień celu i nie dzieli sciana)
        private void CheckGoal()
        {
            if (Goal == null) return;

            bool inRange = Player.Position.DistanceTo(Goal.Position) <= Goal.Radius;

            if (inRange && !IsPathBlocked(Player.Position, Goal.Position))
            {
                IsGoalReached = true;
                JustReachedGoal = true;
                JustStepped = false; //melodia sukcesu bez kroku w tle
            }
        }

        //Pierwsz strefa z listy, w której leży punkt (null = poza strefami)
        private MapZone? FindZone(Point2D point)
        {
            foreach (var zone in Map.Zones)
            {
                foreach (var area in zone.Areas)
                {
                    if (area.Contains(point))
                        return zone;
                }
            }
            return null;
        }

        //Czy punkt wychodzi poza granicę mapy
        public bool IsOutsideBorders(Point2D point)
        {
            return point.X < BorderMargin || point.X > Map.Width - BorderMargin || point.Y < BorderMargin || point.Y > Map.Height - BorderMargin;
        }

        //Granice mapy
        private void ClampToBorders()
        {
            if (Player.X < BorderMargin) Player.X = BorderMargin;
            if (Player.X > Map.Width - BorderMargin) Player.X = Map.Width - BorderMargin;
            if (Player.Y < BorderMargin) Player.Y = BorderMargin;
            if (Player.Y > Map.Height - BorderMargin) Player.Y = Map.Height - BorderMargin;
        }
    }
}
