using System.Drawing;
using Yep.Network.Server.Session;

namespace Yep.Core
{
    internal class Maze
    {
        internal Dictionary<Point, int[,]> DistanceMaps = [];
        internal int Seed = 0;
        internal Random Rand = null!;
        internal bool EnemiesEnabled = true;
        internal uint Size;
        internal Tile.TileType[,] Level = new Tile.TileType[,] { };
        internal List<Enemy> Enemies = [];
        internal bool Perfect = false;
        internal Point Entrance = new(0, 0);
        internal Player Player_ = new();
        internal Enemy.AiMode EnemyAiMode;

        internal void Generate(Enemy.AiMode enemyAiMode, uint size)
        {
            Rand = new(Seed);

            Point builder = new(0, 0);

            Size = size;

            Initialize(size, enemyAiMode);

            builder.X = Rand.Next(0, (int)size) | 1; // Random odd-numbered starting position for the builder
            if (builder.X > size - 1) builder.X -= 2;
            else if (builder.X < 0) builder.X += 2;
            builder.Y = Rand.Next(0, (int)size) | 1;
            if (builder.Y > size - 1) builder.Y -= 2;
            else if (builder.Y < 0) builder.Y += 2;

            Level[builder.X, builder.Y] = Tile.TileType.Entrance; // 2 is entrance
            Player_.Initialize(this);
            Player_.PlayerBlip = new Point(builder.X, builder.Y);
            Entrance = builder;

            Stack<Point> path = new();

            path.Push(new Point(builder.X, builder.Y));

            while (path.Count > 0)
            {

                List<int> possibleMoves = [];

                if (builder.X + 2 < size && Level[builder.X + 2, builder.Y] == Tile.TileType.Wall)
                    possibleMoves.Add(1);

                if (builder.X - 2 >= 0 && Level[builder.X - 2, builder.Y] == Tile.TileType.Wall)
                    possibleMoves.Add(2);

                if (builder.Y + 2 < size && Level[builder.X, builder.Y + 2] == Tile.TileType.Wall)
                    possibleMoves.Add(3);

                if (builder.Y - 2 >= 0 && Level[builder.X, builder.Y - 2] == Tile.TileType.Wall)
                    possibleMoves.Add(4);

                if (possibleMoves.Count < 1)
                {
                    if (path.TryPop(out Point value))
                        builder = value;
                    continue;
                }

                int next = Rand.Next(0, possibleMoves.Count);
                int nextPossibleMove = possibleMoves[next];

                int wallX = builder.X;
                int wallY = builder.Y;

                switch (nextPossibleMove)
                {
                    case 1:
                        wallX += 1;
                        builder.X += 2; // Move Right
                        break;
                    case 2:
                        wallX -= 1;
                        builder.X -= 2; // Move Left
                        break;
                    case 3:
                        wallY += 1;
                        builder.Y += 2; // Move Up
                        break;
                    case 4:
                        wallY -= 1;
                        builder.Y -= 2; // Move Down
                        break;
                }

                Level[wallX, wallY] = Tile.TileType.Point;

                Level[builder.X, builder.Y] = Tile.TileType.Point;

                path.Push(new Point(builder.X, builder.Y));
            }

            Season(size);

            PlaceExit(Player_.PlayerBlip);
        }

        internal void Season(uint size)
        {
            for (int y = 0; y < size; y++) // y
            {
                for (int x = 0; x < size; x++) // x
                {
                    if (x == 0 || x == size - 1 || y == 0 || y == size - 1) continue; // Don't break the border

                    int randN = Rand.Next(0, 1001);

                    if (Level[x, y] == Tile.TileType.Wall && 900 <= randN && !Perfect) // Breaks a wall
                    {                                      // Need to check if there is a path in between cells
                        Level[x, y] = Tile.TileType.Point;
                    }
                    if (EnemiesEnabled && Level[x, y] == Tile.TileType.Point && 990 <= randN && Enemies.Count < Math.Floor(size / 3.0)) // Spawns an enemy
                    {
                        Enemy enemy = new() { aiMode = EnemyAiMode, tile = Tile.TileType.Point };
                        enemy.Initalize(this, x, y);
                        Enemies.Add(enemy);
                    }

                }
            }
        }

        internal void PlaceExit(Point start)
        {
            Queue<(Point pos, int distance)> queue = new();
            HashSet<Point> visited = new();
            (Point pos, int distance) farthestTile = (start, 0);

            queue.Enqueue((start, 1));
            visited.Add(start);

            while (queue.TryDequeue(out var current))
            {
                if (current.pos.X + 1 < Size && CanExplore(Level[current.pos.X + 1, current.pos.Y]) && !visited.Contains(new(current.pos.X + 1, current.pos.Y)))
                {
                    queue.Enqueue((new Point(current.pos.X + 1, current.pos.Y), current.distance + 1));
                    visited.Add(new(current.pos.X + 1, current.pos.Y));
                }

                if (current.pos.X - 1 >= 0 && CanExplore(Level[current.pos.X - 1, current.pos.Y]) && !visited.Contains(new(current.pos.X - 1, current.pos.Y)))
                {
                    queue.Enqueue((new Point(current.pos.X - 1, current.pos.Y), current.distance + 1));
                    visited.Add(new(current.pos.X - 1, current.pos.Y));
                }

                if (current.pos.Y + 1 < Size && CanExplore(Level[current.pos.X, current.pos.Y + 1]) && !visited.Contains(new(current.pos.X, current.pos.Y + 1)))
                {
                    queue.Enqueue((new Point(current.pos.X, current.pos.Y + 1), current.distance + 1));
                    visited.Add(new(current.pos.X, current.pos.Y + 1));
                }

                if (current.pos.Y - 1 >= 0 && CanExplore(Level[current.pos.X, current.pos.Y - 1]) && !visited.Contains(new(current.pos.X, current.pos.Y - 1)))
                {
                    queue.Enqueue((new Point(current.pos.X, current.pos.Y - 1), current.distance + 1));
                    visited.Add(new(current.pos.X, current.pos.Y - 1));
                }

                if (current.distance > farthestTile.distance)
                {
                    farthestTile = current;
                }
            }

            Level[farthestTile.pos.X, farthestTile.pos.Y] = Tile.TileType.Exit;

        }

        internal static bool CanExplore(Tile.TileType type)
        {
            switch (type)
            {
                case Tile.TileType.Wall: return false; // Wall
                case Tile.TileType.Path: return true;   // Empty space
                case Tile.TileType.Entrance: return false;  // Entrance
                case Tile.TileType.Exit: return false;  // Exit
                case Tile.TileType.Enemy: return true;   // Enemy
                case Tile.TileType.Point: return true;   // Point
                default: return false;
            }
        }


        internal void Draw()
        {
            Console.Clear();

            if (Seed % 5 == 0) // Incentive, idk bro
                Sound.Beep((500, 0.4), (750, 0.2), (0, 0.4), (750, 0.2), (0, 0.4), (500, 0.4), (700, 0.2), (0, 0.4), (700, 0.2), (0, 0.4), (500, 0.4), (680, 0.2), (0, 0.4), (680, 0.2), (0, 0.4), (500, 0.4), (650, 1.0));

            for (int y = 0; y < Size; y++)
            {

                for (int x = 0; x < Size; x++)
                {
                    var char_ = Tile.getChar(Level[x, y]);

                    Console.SetCursorPosition(x * 2, y);
                    Console.Write(new string(char_.Item1, char_.Item2));

                }
            }
        }

        internal void Initialize(uint size, Enemy.AiMode enemyAiMode)
        {
            Level = new Tile.TileType[size, size];
            EnemyAiMode = enemyAiMode;
            Enemies.Clear();
            Player_ = new();

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Level[x, y] = Tile.TileType.Wall;
                }
            }
        }

        internal void UpdateEnemies(Session multiplayerSession)
        {
            foreach (Enemy enemy in Enemies)
            {
                enemy.Move(multiplayerSession);
            }
        }

        internal bool IsPlayerAt(Point target)
        {
            foreach(var player in Entry.game.PlayerInfo.Values)
            {
                if (player.Seed == Seed && player.Position == target)
                    return true;
            }
            return false;
        }

        internal bool HasTile(Point target)
        {
            if (Level.GetLength(0) > target.X && Level.GetLength(1) > target.Y && target.X >= 0 && target.Y >= 0)
                return true;
            return false;
        }

        internal (List<Point> Line, bool Terminated) GetLine(Point startingPoint, Point direction, uint maxLength, params Tile.TileType[] terminators)
        {
            List<Point> line = [];

            for (int i = 0; HasTile(new Point(startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y))) && i < maxLength; i++)
            {
                line.Add(new Point(startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y)));
                if (terminators.Contains(Level[startingPoint.X + (i * direction.X), startingPoint.Y + (i * direction.Y)]))
                    return (line, true);
            }

            return (line, false);
        }

        internal static Tile.TileType[,] Deserialize(string input)
        {
            string[] rows = input.Split(';', StringSplitOptions.RemoveEmptyEntries);
            int rowCount = rows.Length;
            int colCount = rows[0].Split(',').Length;

            Tile.TileType[,] result = new Tile.TileType[rowCount, colCount];

            for (int i = 0; i < rowCount; i++)
            {
                string[] cols = rows[i].Split(',');

                for (int j = 0; j < colCount; j++)
                    result[i, j] = (Tile.TileType)int.Parse(cols[j]);
            }

            return result;
        }

        internal string Serialize()
        {
            int rowCount = Level.GetLength(0);
            int colCount = Level.GetLength(1);
            var rows = new string[rowCount];

            for (int i = 0; i < rowCount; i++)
            {
                var cols = new int[colCount];
                for (int j = 0; j < colCount; j++)
                {
                    cols[j] = (int)Level[i, j];
                }
                rows[i] = string.Join(",", cols);
            }

            return string.Join(";", rows);
        }

    }
}
