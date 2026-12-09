using System.Drawing;

namespace Yep.Core
{
    internal class Player
    {
        Maze Maze_ = null!;
        internal Point PlayerBlip = new(0, 0);

        internal enum Direction
        {
            Left,
            Right,
            Up,
            Down
        }
        internal static bool CanMoveTo(Tile.TileType type)
        {
            switch (type)
            {
                case Tile.TileType.Wall: return false;
                case Tile.TileType.Path: return true;
                case Tile.TileType.Entrance: return true;
                case Tile.TileType.Exit: return true;
                case Tile.TileType.Enemy: return false;
                case Tile.TileType.Point: return true;
                default: return false;
            }
        }

        List<Point> line = [];
        internal void DrawLine(Point startingPoint, Point direction, uint length)
        {
            string pointer = "~~";
            if (direction.X == 0)
                pointer = "##";

            if (startingPoint == PlayerBlip)
                startingPoint = new Point(PlayerBlip.X + direction.X, PlayerBlip.Y + direction.Y);

            EraseLine(line, PlayerBlip, Maze_);

            if (Maze_.GetLine(startingPoint, direction, length, Tile.TileType.Wall, Tile.TileType.Enemy) is var line_ && line_.Terminated)
                Console.ForegroundColor = ConsoleColor.Green;
            else Console.ForegroundColor = ConsoleColor.Red;

            line = line_.Line;

            for (int i = 0; i < line.Count; i++)
            {
                if (line.Count - 2 < i)
                    break;

                Console.SetCursorPosition(line[i].X * 2, line[i].Y);
                Console.Write(pointer);
            }
        }

        internal static void EraseLine(List<Point> line, Point playerPosition, Maze maze)
        {
            if (line.Count > 0 && line[0] == playerPosition)
                line.RemoveAt(0);

            foreach (Point point in line)
            {
                Console.SetCursorPosition(point.X * 2, point.Y);
                Console.Write("  ");
                Console.SetCursorPosition(point.X * 2, point.Y);
                var char_ = Tile.getChar(maze.Level[point.X, point.Y]);
                Console.Write(new string(char_.Item1, char_.Item2));
            }
        }

        internal void Initialize(Maze maze)
        {
            Maze_ = maze;
        }

    }

}