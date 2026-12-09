namespace Yep.Core
{
    internal static class Tile
    {

        internal enum TileType
        {
            Wall,
            Path,
            Player,
            Entrance,
            Exit,
            Enemy,
            Point
        }

        internal static Tuple<char, int> getChar(TileType type)
        {
            switch (type)
            {
                case TileType.Wall:
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    return new('#', 2);
                case TileType.Path:
                    Console.ForegroundColor = ConsoleColor.White;
                    return new(' ', 2);
                case TileType.Player: 
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    return new('@', 1);
                case TileType.Entrance:
                    Console.ForegroundColor = ConsoleColor.DarkYellow;
                    return new('E', 2);
                case TileType.Exit:
                    Console.ForegroundColor = ConsoleColor.Green;
                    return new('X', 2);
                case TileType.Enemy:
                    Console.ForegroundColor = ConsoleColor.Red;
                    return new('&', 1);
                case TileType.Point:
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    return new('.', 1);
                default: // Unknown
                    Console.ForegroundColor = ConsoleColor.Red;
                    return new('?', 1);
            }
        }

    }
}
