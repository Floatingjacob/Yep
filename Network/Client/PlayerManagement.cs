using System.Drawing;
using Yep.Core;
using Yep.Core.Configuration;

namespace Yep.Network.Client
{
    internal partial class Client
    {
        private int Score = 0;

        private void HandleName(List<string> args)
        {
            if (args.Count == 0)
                send(Packet.New(PacketType.Name, Name));
            else
            {
                Name = args[0];
                Configuration.Save();
            }
        }

        private void HandleScore(List<string> args)
        {
            if (args.Count == 1 && int.TryParse(args[0], out int newScore))
            {
                if (newScore > Score)
                    Sound.Beep((600, 0.05));
                Score = newScore;
            }
            else Mon.Push("**red**Received malformed score packet");
        }

        private void HandlePeerDisconnect(List<string> args)
        {
            if (args.Count != 2)
            {
                Mon.Push("**red**Received malformed disconnect packet**gray**");
                return;
            }

            string[] pos_ = args[0].Split(',');

            if (pos_.Length != 2
                || !int.TryParse(pos_[0], out int x_)
                || !int.TryParse(pos_[1], out int y_))
            {
                Mon.Push("**red**Received malformed disconnect packet**gray**");
                return;
            }

            Point tile_ = new(x_, y_);

            if (!RemotePlayersOnTile.TryGetValue(tile_, out List<(string ID, char Mover)>? items))
                return;

            foreach (var item in items)
            {
                if (item.ID == args[1])
                {
                    RemotePlayersOnTile[tile_].Remove(item);
                    break;
                }
            }

            if (PauseMenuOpen) return;

            Console.SetCursorPosition(tile_.X * 2, tile_.Y + 1); // need to check if other players are on this tile
            Console.Write(Tile.getChar(Level[tile_.X, tile_.Y]).Item1);

        }
    }
}