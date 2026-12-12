using System.Drawing;
using Yep.Network.Server;

namespace Yep.Core
{
    internal class Enemy
    {
        internal Point Target = new(-1, -1);
        internal Point Position = new(0, 0);
        private string targetPlayer = "idk bro";
        private int Steps = 0;
        internal Tile.TileType tile = Tile.TileType.Point;
        internal required AiMode aiMode;
        private Maze maze = null!;

        internal void Move(Session multiplayerSession)
        {
            Tuple<char, int> char_;

            maze.Level[Position.X, Position.Y] = tile;

            multiplayerSession.UpdateTile(maze.Seed, Position, tile);
           

            switch (aiMode)
            {
                case AiMode.Dumb:
                    MoveRandom();
                    break;
                case AiMode.LOS:
                    MoveLOS();
                    break;
                case AiMode.BFS:

                    string ID = PlayerInSight();

                    if (Steps > Entry.game.maxEnemyStepsWithoutSight)
                    {
                        targetPlayer = "idk bro";
                        Target = new(-1, -1);
                    }

                    if (ID != "idk bro")
                    {
                        targetPlayer = ID;
                        Steps = 0;
                    }

                    if (targetPlayer != "idk bro")
                        if (Entry.game.PlayerInfo.TryGetValue(targetPlayer, out var target)) // Player could've disconnected
                            Target = target.Position;
                        else
                        {
                            targetPlayer = "idk bro";
                            Target = new(-1, -1);
                        }

                    CalculateDistanceMap(Target);
                    MoveBFS();

                    break;
            }

            tile = maze.Level[Position.X, Position.Y];                   // Store old tile
            maze.Level[Position.X, Position.Y] = Tile.TileType.Enemy;    // Set tile as enemy

            multiplayerSession.UpdateTile(maze.Seed, Position, Tile.TileType.Enemy);
        }

        private static bool CanMoveTo(Tile.TileType type)
        {
            switch (type)
            {
                case Tile.TileType.Wall: return false;
                case Tile.TileType.Path: return true;
                case Tile.TileType.Entrance: return false;
                case Tile.TileType.Exit: return false;
                case Tile.TileType.Enemy: return false;
                case Tile.TileType.Point: return true;
                default: return false;
            }
        }

        private void MoveRandom()
        {
            int direction = maze.Rand.Next(0, 4);

            switch (direction)
            {
                case 0:
                    if (!maze.IsPlayerAt(new(Position.X - 1, Position.Y)) && maze.HasTile(new Point(Position.X - 1, Position.Y)) && CanMoveTo(maze.Level[Position.X - 1, Position.Y]))
                        Position.X -= 1;
                    break;
                case 1:
                    if (!maze.IsPlayerAt(new(Position.X + 1, Position.Y)) && maze.HasTile(new Point(Position.X + 1, Position.Y)) && CanMoveTo(maze.Level[Position.X + 1, Position.Y]))
                        Position.X += 1;
                    break;
                case 2:
                    if (!maze.IsPlayerAt(new(Position.X, Position.Y - 1)) && maze.HasTile(new Point(Position.X, Position.Y - 1)) && Position.Y > 0 && CanMoveTo(maze.Level[Position.X, Position.Y - 1]))
                        Position.Y -= 1;
                    break;
                case 3:
                    if (!maze.IsPlayerAt(new(Position.X, Position.Y + 1)) && maze.HasTile(new Point(Position.X, Position.Y + 1)) && Position.Y < maze.Size - 1 && CanMoveTo(maze.Level[Position.X, Position.Y + 1]))
                        Position.Y += 1;
                    break;
            }
        }

        private void MoveLOS()
        {
            if (!maze.IsPlayerAt(new(Position.X + 1, Position.Y)) && DirectionHasPlayer(Position, new Point(1, 0)).truth)
                Position = new(Position.X + 1, Position.Y);
            else if (!maze.IsPlayerAt(new(Position.X - 1, Position.Y)) && DirectionHasPlayer(Position, new Point(-1, 0)).truth)
                Position = new(Position.X - 1, Position.Y);
            else if (!maze.IsPlayerAt(new(Position.X, Position.Y + 1)) && DirectionHasPlayer(Position, new Point(0, 1)).truth)
                Position = new(Position.X, Position.Y + 1);
            else if (!maze.IsPlayerAt(new(Position.X, Position.Y - 1)) && DirectionHasPlayer(Position, new Point(0, -1)).truth)
                Position = new(Position.X, Position.Y - 1);
            else MoveRandom();
        }

        private string PlayerInSight()
        {
            if (DirectionHasPlayer(Position, new Point(1, 0)) is var a && a.truth)
                return a.ID;
            else if (DirectionHasPlayer(Position, new Point(-1, 0)) is var b && b.truth)
                return b.ID;
            else if (DirectionHasPlayer(Position, new Point(0, 1)) is var c && c.truth)
                return c.ID;
            else if (DirectionHasPlayer(Position, new Point(0, -1)) is var d && d.truth)
                return d.ID;
            else return "idk bro";
        }

        private (bool truth, string ID) DirectionHasPlayer(Point startingPoint, Point direction)
        {
            for (int i = 1;
                maze.HasTile(new Point(startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y))) &&
                CanMoveTo(maze.Level[startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y)]); i++)
            {
                foreach (var kv in Entry.game.PlayerInfo)
                    if (kv.Value.Seed == maze.Seed && kv.Value.Position == new Point(startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y)))
                        return (true, kv.Key);
            }
            return (false, "idk bro");
        }

        private void MoveBFS()
        {
            if (!maze.HasTile(Target))
            {
                MoveRandom();
                return;
            }

            int[,] DistanceMap = maze.DistanceMaps[Target];
            int distance = DistanceMap[Position.X, Position.Y];

            if (distance <= 1)
                return;

            if (maze.HasTile(new Point(Position.X + 1, Position.Y)) && CanMoveTo(maze.Level[Position.X + 1, Position.Y]) && DistanceMap[Position.X + 1, Position.Y] == distance - 1)
                Position = new Point(Position.X + 1, Position.Y);
            else if (maze.HasTile(new Point(Position.X - 1, Position.Y)) && CanMoveTo(maze.Level[Position.X - 1, Position.Y]) && DistanceMap[Position.X - 1, Position.Y] == distance - 1)
                Position = new Point(Position.X - 1, Position.Y);
            else if (maze.HasTile(new Point(Position.X, Position.Y + 1)) && CanMoveTo(maze.Level[Position.X, Position.Y + 1]) && DistanceMap[Position.X, Position.Y + 1] == distance - 1)
                Position = new Point(Position.X, Position.Y + 1);
            else if (maze.HasTile(new Point(Position.X, Position.Y - 1)) && CanMoveTo(maze.Level[Position.X, Position.Y - 1]) && DistanceMap[Position.X, Position.Y - 1] == distance - 1)
                Position = new Point(Position.X, Position.Y - 1);
            //else MoveRandom();

            Steps++;

        }

        internal void CalculateDistanceMap(Point subject)
        {
            if (maze.DistanceMaps.ContainsKey(subject) || subject == new Point(-1, -1))
                return;

            int[,] distanceMap = new int[maze.Size, maze.Size];

            for (int y = 0; y < maze.Level.GetLength(1); y++)
                for (int x = 0; x < maze.Level.GetLength(0); x++)
                    distanceMap[x, y] = -2;

            Queue<(Point point, int distance)> queue = new();
            HashSet<Point> visited = new();

            distanceMap[subject.X, subject.Y] = 0;

            queue.Enqueue((subject, 0));
            visited.Add(subject);

            while (queue.TryDequeue(out (Point point, int distance) item))
            {
                if (maze.HasTile(new Point(item.point.X + 1, item.point.Y)) && !visited.Contains(new Point(item.point.X + 1, item.point.Y)))
                {
                    if (maze.Level[item.point.X + 1, item.point.Y] != Tile.TileType.Enemy && !CanMoveTo(maze.Level[item.point.X + 1, item.point.Y]))
                        distanceMap[item.point.X + 1, item.point.Y] = -2;
                    else
                    {
                        queue.Enqueue((new Point(item.point.X + 1, item.point.Y), item.distance + 1));
                        distanceMap[item.point.X + 1, item.point.Y] = item.distance + 1;
                    }
                    visited.Add(new Point(item.point.X + 1, item.point.Y));
                }

                if (maze.HasTile(new Point(item.point.X - 1, item.point.Y)) && !visited.Contains(new Point(item.point.X - 1, item.point.Y)))
                {
                    if (maze.Level[item.point.X - 1, item.point.Y] != Tile.TileType.Enemy && !CanMoveTo(maze.Level[item.point.X - 1, item.point.Y]))
                        distanceMap[item.point.X - 1, item.point.Y] = -2;
                    else
                    {
                        queue.Enqueue((new Point(item.point.X - 1, item.point.Y), item.distance + 1));
                        distanceMap[item.point.X - 1, item.point.Y] = item.distance + 1;
                    }
                    visited.Add(new Point(item.point.X - 1, item.point.Y));
                }

                if (maze.HasTile(new Point(item.point.X, item.point.Y + 1)) && !visited.Contains(new Point(item.point.X, item.point.Y + 1)))
                {
                    if (maze.Level[item.point.X, item.point.Y + 1] != Tile.TileType.Enemy && !CanMoveTo(maze.Level[item.point.X, item.point.Y + 1]))
                        distanceMap[item.point.X, item.point.Y + 1] = -2;
                    else
                    {
                        queue.Enqueue((new Point(item.point.X, item.point.Y + 1), item.distance + 1));
                        distanceMap[item.point.X, item.point.Y + 1] = item.distance + 1;
                    }
                    visited.Add(new Point(item.point.X, item.point.Y + 1));
                }

                if (maze.HasTile(new Point(item.point.X, item.point.Y - 1)) && !visited.Contains(new Point(item.point.X, item.point.Y - 1)))
                {
                    if (maze.Level[item.point.X, item.point.Y - 1] != Tile.TileType.Enemy && !CanMoveTo(maze.Level[item.point.X, item.point.Y - 1]))
                        distanceMap[item.point.X, item.point.Y - 1] = -2;
                    else
                    {
                        queue.Enqueue((new Point(item.point.X, item.point.Y - 1), item.distance + 1));
                        distanceMap[item.point.X, item.point.Y - 1] = item.distance + 1;
                    }
                    visited.Add(new Point(item.point.X, item.point.Y - 1));
                }
            }

            maze.DistanceMaps[subject] = distanceMap;
        }

        internal void Initalize(Maze _maze, int x, int y)
        {
            maze = _maze;
            Position = new Point(x, y);
            maze.Level[Position.X, Position.Y] = Tile.TileType.Enemy;
        }

        internal enum AiMode
        {
            Dumb,
            LOS,
            BFS
        }

    }
}
