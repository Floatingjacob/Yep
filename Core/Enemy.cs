using System.Drawing;
using Yep.Network.Server;

namespace Yep.Core
{
    internal class Enemy
    {
        internal int[] Target = [-1, -1];
        private int[] Position = [0, 0];
        private string targetPlayer = "idk bro";
        private int Steps = 0;
        internal int Tile = 0;
        internal required AiMode aiMode;
        private Maze maze = null!;

        internal void Move(Session? multiplayerSession = null)
        {
            Tuple<char, int> char_;

            maze.Level[Position[0], Position[1]] = Tile;

            if (multiplayerSession != null)
            {
                multiplayerSession.UpdateTile(maze.Seed, Position[0], Position[1], Tile);
            }
            else
            {
                Console.SetCursorPosition(Position[0] * 2, Position[1]);

                char_ = Maze.getChar(maze.Level[Position[0], Position[1]]);

                Console.Write(new string(char_.Item1, char_.Item2));
            }

            switch (aiMode)
            {
                case AiMode.Dumb:
                    MoveRandom();
                    break;
                case AiMode.LOS:
                    if (multiplayerSession != null)
                        MoveLOS(true);
                    else MoveLOS(false);
                    break;
                case AiMode.BFS:
                    string ID = PlayerInSight(multiplayerSession != null);

                    if (Steps > Entry.game.maxEnemyStepsWithoutSight)
                    {
                        targetPlayer = "idk bro";
                        Target = [-1, -1];
                    }

                    if (ID != "idk bro")
                    {
                        targetPlayer = ID;
                        Steps = 0;
                    }

                    if (targetPlayer == "local")
                        Target = maze.Player_.PlayerBlip;
                    else if (targetPlayer != "idk bro")
                        Target = Entry.game.PlayerInfo[targetPlayer].Position;

                    CalculateDistanceMap(Target[0], Target[1]);
                    MoveBFS();

                    break;
            }

            Tile = maze.Level[Position[0], Position[1]]; // Store old tile
            maze.Level[Position[0], Position[1]] = 4;    // Set tile as enemy

            if (multiplayerSession != null)
                multiplayerSession.UpdateTile(maze.Seed, Position[0], Position[1], 4);
            else
            {
                Console.SetCursorPosition(Position[0] * 2, Position[1]);

                char_ = Maze.getChar(4);

                Console.Write(char_.Item1);
            }
        }

        private static bool CanMoveTo(int type)
        {
            switch (type)
            {
                case -1: return false; // Wall
                case 0: return true;   // Empty space
                case 2: return false;  // Entrance
                case 3: return false;  // Exit
                case 4: return false;  // Enemy
                case 5: return true;   // Point
                default: return false;
            }
        }

        private void MoveRandom()
        {
            int direction = maze.Rand.Next(0, 4);

            switch (direction)
            {
                case 0:
                    if (maze.HasTile(Position[0] - 1, Position[1]) && CanMoveTo(maze.Level[Position[0] - 1, Position[1]]))
                        Position[0] -= 1;
                    break;
                case 1:
                    if (maze.HasTile(Position[0] + 1, Position[1]) && CanMoveTo(maze.Level[Position[0] + 1, Position[1]]))
                        Position[0] += 1;
                    break;
                case 2:
                    if (maze.HasTile(Position[0], Position[1] - 1) && Position[1] > 0 && CanMoveTo(maze.Level[Position[0], Position[1] - 1]))
                        Position[1] -= 1;
                    break;
                case 3:
                    if (maze.HasTile(Position[0], Position[1] + 1) && Position[1] < maze.Size - 1 && CanMoveTo(maze.Level[Position[0], Position[1] + 1]))
                        Position[1] += 1;
                    break;
            }
        }

        private void MoveLOS(bool multiplayer)
        {
            int x = Position[0];
            int y = Position[1];

            if (DirectionHasPlayer(Position, [1, 0], multiplayer).truth)
                Position = [x + 1, y];
            else if (DirectionHasPlayer(Position, [-1, 0], multiplayer).truth)
                Position = [x - 1, y];
            else if (DirectionHasPlayer(Position, [0, 1], multiplayer).truth)
                Position = [x, y + 1];
            else if (DirectionHasPlayer(Position, [0, -1], multiplayer).truth)
                Position = [x, y - 1];
            else MoveRandom();
        }

        private string PlayerInSight(bool multiplayer)
        {
            if (DirectionHasPlayer(Position, [1, 0], multiplayer) is var a && a.truth)
                return a.ID;
            else if (DirectionHasPlayer(Position, [-1, 0], multiplayer) is var b && b.truth)
                return b.ID;
            else if (DirectionHasPlayer(Position, [0, 1], multiplayer) is var c && c.truth)
                return c.ID;
            else if (DirectionHasPlayer(Position, [0, -1], multiplayer) is var d && d.truth)
                return d.ID;
            else return "idk bro";
        }

        private (bool truth, string ID) DirectionHasPlayer(int[] startingPoint, int[] direction, bool multiplayer)
        {
            for (int i = 1;
                maze.HasTile(startingPoint[0] + (i * direction[0]), 
                startingPoint[1] + (i * direction[1])) &&
                CanMoveTo(maze.Level[startingPoint[0] + (i * direction[0]), 
                startingPoint[1] + (i * direction[1])]); i++)
            {
                if (multiplayer)
                {
                    foreach (var kv in Entry.game.PlayerInfo)
                        if (kv.Value.Seed == maze.Seed && kv.Value.Position.SequenceEqual([startingPoint[0] + (i * direction[0]), startingPoint[1] + (i * direction[1])]))
                            return (true, kv.Key);
                }
                else if (maze.Player_.PlayerBlip.SequenceEqual([startingPoint[0] + (i * direction[0]), startingPoint[1] + (i * direction[1])]))
                    return (true, "local");
            }

            return (false, "idk bro");
        }

        private void MoveBFS()
        {
            if (!maze.HasTile(Target[0], Target[1]))
            {
                MoveRandom();
                return;
            }
            int[,] DistanceMap = maze.DistanceMaps[$"{Target[0]},{Target[1]}"];
            int distance = DistanceMap[Position[0], Position[1]];
            int x = Position[0];
            int y = Position[1];

            if (distance <= 0)
                return;

            if (maze.HasTile(x + 1, y) && CanMoveTo(maze.Level[x + 1, y]) && DistanceMap[x + 1, y] == distance - 1)
                Position = [x + 1, y];
            else if (maze.HasTile(x - 1, y) && CanMoveTo(maze.Level[x - 1, y]) && DistanceMap[x - 1, y] == distance - 1)
                Position = [x - 1, y];
            else if (maze.HasTile(x, y + 1) && CanMoveTo(maze.Level[x, y + 1]) && DistanceMap[x, y + 1] == distance - 1)
                Position = [x, y + 1];
            else if (maze.HasTile(x, y - 1) && CanMoveTo(maze.Level[x, y - 1]) && DistanceMap[x, y - 1] == distance - 1)
                Position = [x, y - 1];
            else MoveRandom();

            Steps++;

        }

        internal void CalculateDistanceMap(int subjectX, int subjectY)
        {
            if (maze.DistanceMaps.ContainsKey($"{subjectX},{subjectY}") || Target.SequenceEqual([-1, -1]))
                return;

            int[,] distanceMap = new int[maze.Size, maze.Size];

            for (int y = 0; y < maze.Level.GetLength(1); y++)
                for (int x = 0; x < maze.Level.GetLength(0); x++)
                    distanceMap[x, y] = -2;

            Queue<int[]> queue = new();
            HashSet<(int, int)> visited = new();

            distanceMap[subjectX, subjectY] = 0;

            queue.Enqueue([subjectX, subjectY, 0]);
            visited.Add((subjectX, subjectY));

            while (queue.TryDequeue(out int[]? item))
            {
                if (maze.HasTile(item[0] + 1, item[1]) && !visited.Contains((item[0] + 1, item[1])))
                {
                    if (maze.Level[item[0] + 1, item[1]] != 4 && !CanMoveTo(maze.Level[item[0] + 1, item[1]]))
                        distanceMap[item[0] + 1, item[1]] = -2;
                    else
                    {
                        queue.Enqueue([item[0] + 1, item[1], item[2] + 1]);
                        distanceMap[item[0] + 1, item[1]] = item[2] + 1;
                    }
                    visited.Add((item[0] + 1, item[1]));
                }

                if (maze.HasTile(item[0] - 1, item[1]) && !visited.Contains((item[0] - 1, item[1])))
                {
                    if (maze.Level[item[0] - 1, item[1]] != 4 && !CanMoveTo(maze.Level[item[0] - 1, item[1]]))
                        distanceMap[item[0] - 1, item[1]] = -2;
                    else
                    {
                        queue.Enqueue([item[0] - 1, item[1], item[2] + 1]);
                        distanceMap[item[0] - 1, item[1]] = item[2] + 1;
                    }
                    visited.Add((item[0] - 1, item[1]));
                }

                if (maze.HasTile(item[0], item[1] + 1) && !visited.Contains((item[0], item[1] + 1)))
                {
                    if (maze.Level[item[0], item[1] + 1] != 4 && !CanMoveTo(maze.Level[item[0], item[1] + 1]))
                        distanceMap[item[0], item[1] + 1] = -2;
                    else
                    {
                        queue.Enqueue([item[0], item[1] + 1, item[2] + 1]);
                        distanceMap[item[0], item[1] + 1] = item[2] + 1;
                    }
                    visited.Add((item[0], item[1] + 1));
                }

                if (maze.HasTile(item[0], item[1] - 1) && !visited.Contains((item[0], item[1] - 1)))
                {
                    if (maze.Level[item[0], item[1] - 1] != 4 && !CanMoveTo(maze.Level[item[0], item[1] - 1]))
                        distanceMap[item[0], item[1] - 1] = -2;
                    else
                    {
                        queue.Enqueue([item[0], item[1] - 1, item[2] + 1]);
                        distanceMap[item[0], item[1] - 1] = item[2] + 1;
                    }
                    visited.Add((item[0], item[1] - 1));
                }
            }

            maze.DistanceMaps[$"{Target[0]},{Target[1]}"] = distanceMap;
        }

        internal void Initalize(Maze _maze, int x, int y)
        {
            maze = _maze;
            Position = [x, y];
            maze.Level[Position[0], Position[1]] = 4;
        }

        internal enum AiMode
        {
            Dumb,
            LOS,
            BFS
        }

    }
}
