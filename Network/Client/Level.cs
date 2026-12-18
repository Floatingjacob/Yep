using System.Drawing;
using WebSocketSharp;
using Yep.Core;

namespace Yep.Network.Client
{
    internal partial class Client
    {
        private Tile.TileType[,] Level = new Tile.TileType[,] { };
        private Dictionary<Point, List<(string ID, char Mover)>> RemotePlayersOnTile = [];
        private Point Position = new(0, 0);

        private void HandleLevel(List<string> args)
        {
            if (args.Count != 2)
            {
                Close(CloseStatusCode.InvalidData, "Received malformed level packet");
                return;
            }
            Level = Maze.Deserialize(args[0]);
        }

        private void HandlePlayerPosition(List<string> args)
        {
            if (args.Count != 4)
            {
                Mon.Push("**red**Received malformed position packet**gray**");
                return;
            }

            string[] newPos = args[0].Split(',');
            string[] oldPos = args[1].Split(',');

            if (newPos.Length != 2
                || oldPos.Length != 2
                || !int.TryParse(newPos[0], out int newX)
                || !int.TryParse(newPos[1], out int newY)
                || !int.TryParse(oldPos[0], out int oldX)
                || !int.TryParse(oldPos[1], out int oldY))
            {
                Mon.Push("**red**Received malformed position packet**gray**");
                return;
            }

            Point position = new(newX, newY);
            Point oldPosition = new(oldX, oldY);

            if (!RemotePlayersOnTile.ContainsKey(position))
                RemotePlayersOnTile[position] = [];
            if (!RemotePlayersOnTile.ContainsKey(oldPosition))
                RemotePlayersOnTile[oldPosition] = [];

            if (PauseMenuOpen)
                return;

            var char_ = Tile.getChar(Level[oldPosition.X, oldPosition.Y]);

            if (args[2] == ID)
            {
                if (Level[position.X, position.Y] == Tile.TileType.Exit)
                {
                    send(Packet.New(PacketType.NextLevel));
                    return;
                }

                Position = position;

                if (position == oldPosition)
                    Sound.Beep((200, 0.05)); // Can't move
                else if (Level[position.X, position.Y] == Tile.TileType.Path)
                    Sound.Beep((500, 0.05)); // On empty tile

                Console.SetCursorPosition(oldPosition.X * 2, oldPosition.Y + 1);

                if (RemotePlayersOnTile[oldPosition].Count > 0) // If one or more remote players are on the tile, redraw one
                    Console.Write(RemotePlayersOnTile[oldPosition][0].Mover);
                else Console.Write(new string(char_.Item1, char_.Item2));

                Console.SetCursorPosition(position.X * 2, position.Y + 1);
                Console.Write(Tile.getChar(Tile.TileType.Player).Item1);

                Console.ForegroundColor = ConsoleColor.White;
                return;
            }

            if (oldPosition != position)
            {
                RemotePlayersOnTile[position].Add((args[2], args[3][0]));
                RemotePlayersOnTile[oldPosition].Remove((args[2], args[3][0]));
            }

            // if (PauseMenuOpen) return;

            if (oldPosition != Position) // Don't draw over the local player
            {
                Console.SetCursorPosition(oldPosition.X * 2, oldPosition.Y + 1);
                Console.Write(new string(char_.Item1, char_.Item2));
            }
            if (position != Position) // Don't draw over the local player
            {
                Console.SetCursorPosition(position.X * 2, position.Y + 1);
                Console.Write(args[3]);
            }
        }

        private void HandleUpdateTile(List<string> args)
        {
            if (args.Count != 2)
            {
                Mon.Push("**red**Received malformed tile update packet**gray**");
                return;
            }

            string[] pos = args[0].Split(',');

            if (pos.Length != 2
                || !int.TryParse(pos[0], out int x)
                || !int.TryParse(pos[1], out int y)
                || !int.TryParse(args[1], out int newTile))
            {
                Mon.Push("**red**Received malformed tile update packet**gray**");
                return;
            }

            Point tile = new(x, y);
            Tile.TileType newTile_ = (Tile.TileType)newTile;
            Level[tile.X, tile.Y] = newTile_;

            if (!RemotePlayersOnTile.ContainsKey(tile))
                RemotePlayersOnTile[tile] = [];

            if (PauseMenuOpen) return;

            if (newTile_ == Tile.TileType.Enemy || tile != Position && RemotePlayersOnTile[tile].Count <= 0)
            { // Enemies can draw over local and remote players
                Console.SetCursorPosition(tile.X * 2, tile.Y + 1);
                Console.Write(Tile.getChar(Level[tile.X, tile.Y]).Item1);
            }
        }

        internal void Draw()
        {
            Console.Clear();

            for (int y = 0; y < Level.GetLongLength(1); y++)
            {
                for (int x = 0; x < Level.GetLongLength(0); x++)
                {
                    var char_ = Tile.getChar(Level[x, y]);

                    Console.SetCursorPosition(x * 2, y + 1);
                    Console.Write(new string(char_.Item1, char_.Item2));
                }
            }
            send(Packet.New(PacketType.GetPlayers));
        }
    }
}