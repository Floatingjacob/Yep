namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void HandleName(List<string> args)
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot change your name right now."));
                return;
            }

            if (args.Count <= 0)
            {
                server.mon.Push($"**red**Received malformed name packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name_) ? name_ : ID)}\"");
                return;
            }

            game.PlayerNames.TryGetValue(Token, out string? oldName);

            string name = args[0];
            int num = 0;

            if (!Server.IsValidName(name))
            {
                send(Packet.New(PacketType.Message, "**red**The supplied name is invalid. Your name has not been changed.**white**"));
                return;
            }

            while (game.PlayerNames.ContainsValue(name)) // players can't have the exact same name
            {
                num++;
                name = $"{args[0]}{num}";
            }

            game.ModifyPlayerNames(Token, name);
            game.ModifyPlayerInfo(Token, (game.PlayerInfo[Token].Seed, game.PlayerInfo[Token].Position, game.PlayerInfo[Token].OldPosition, name[0]));

            string message = $"Player {oldName ?? ID} renamed to {name}";

            server.mon.Push(message);
            send(Packet.New(PacketType.Name, name));
            Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());
        }
        private void HandleGetPlayers(List<string> args)
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot request players right now."));
                return;
            }

            if (args.Count > 0)
            {
                if (args[0] == "list")
                    send(Packet.New(PacketType.Message, $"\n**green**A list of players has been assembled\n{server.PlayerInfos()}"));
                else server.mon.Push($"**red**Received malformed get players packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");
                return;
            }

            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[Token].Seed)
                    send(Packet.New(PacketType.PlayerPosition, $"{player.Value.Position.X},{player.Value.Position.Y}", $"{player.Value.OldPosition.X},{player.Value.OldPosition.Y}", game.Association[player.Key], player.Value.Mover.ToString()));
            }
        }

        private void RemoveState(string token)
        {
            game.Association!.Remove(token, out _);
            game.ModifyPlayerInfo(token, remove: true);
            game.ModifyPlayerNames(token, remove: true);
            game.ModifyPlayerScores(token, remove: true);
        }

    }
}