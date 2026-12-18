using System.Drawing;
using Yep.Core;

namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void SendPlayer()
        {
            // Broadcast the current connection's player to all other players on the same seed
            foreach (var client in game.Clients)
            {
                string token = null!;
                foreach (var kv in game.Association)
                {
                    if (client.ID == kv.Value)
                    {
                        token = kv.Key;
                        break;
                    }
                }
                if (game.PlayerInfo[token].Seed == game.PlayerInfo[Token].Seed)
                    Sessions.SendTo(Packet.New(PacketType.PlayerPosition, $"{game.PlayerInfo[Token].Position.X},{game.PlayerInfo[Token].Position.Y}", $"{game.PlayerInfo[Token].OldPosition.X},{game.PlayerInfo[Token].OldPosition.Y}", ID, game.PlayerInfo[Token].Mover.ToString()).Serialize(), game.Association[token]);
            }
        }

        internal void UpdateTile(int seed, Point target, Tile.TileType newTile)
        {
            game.UpdateMazeTile(seed, target.X, target.Y, newTile);

            foreach (var client in game.Clients)
            {
                string token = null!;
                foreach (var kv in game.Association)
                {
                    if (client.ID == kv.Value)
                    {
                        token = kv.Key;
                        break;
                    }
                }
                if (token == null) continue;
                if (game.PlayerInfo[token].Seed == game.PlayerInfo[Token].Seed)
                    Sessions.SendTo(Packet.New(PacketType.UpdateTile, $"{target.X},{target.Y}", ((int)newTile).ToString()).Serialize(), game.Association[token]);
            }
        }
    }
}