using System;
using System.Collections.Generic;
using System.Text;

namespace App.Core
{
    public class GameWorld
    {
        //Prędkości 
        public const double MoveSpeed = 3.0; //m per sekunda
        public const double TurnSpeed = 90.0; //stopnie per sekunda
        public const double MaxDeltaTime = 0.05; //maks. krok czasu
        public const double BorderMargin = 0.5; //odstęp gracza od granicy mapy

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

        public GameWorld(Map map)
        {
            Map = map;
            Map.Walls ??= new List<Wall>();
            Map.Landmarks ??= new List<SoundLandmark>();            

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
        }

        //Jeden krok symulacji
        public void Update(double deltaTime, MovementInput input)
        {
            JustBumped = false;
            JustReachedGoal = false;
            BumpDirection = default;

            //Po dojściu do celu gracz stoi do restartu
            if (IsGoalReached) return;

            double dt = Math.Clamp(deltaTime, 0.0, MaxDeltaTime);

            UpdateRotation(dt, input);
            UpdatePosition(dt, input);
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
            Point2D to = from + move * (MoveSpeed * dt);

            bool blocked = IsOutsideBorders(to) || IsPathBlocked(from, to);
            JustBumped = blocked && !IsBlocked;
            IsBlocked = blocked;

            BumpDirection = blocked ? move : default;

            if (!blocked)
            {
                Player.X = to.X;
                Player.Y = to.Y;
            }
        }

        //Czy odcinek ruchu przecina ścianę
        private bool IsPathBlocked(Point2D from, Point2D to)
        {
            foreach (var wall in Map.Walls)
            {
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
            }
        }

        //Czy punkt wychodzi poza granicę mapy
        private bool IsOutsideBorders(Point2D point)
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
