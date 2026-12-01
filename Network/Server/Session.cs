using WebSocketSharp;
using WebSocketSharp.Server;
using Yep.Core;

namespace Yep.Network.Server
{
    internal class Session(GameState game, Server server) : WebSocketBehavior
    {
        bool authenticated = false;
        protected override void OnOpen()
        {
            game.ModifyClientList(this, false);
            Send(Packet.New(PacketType.ConnectionReceived, ID).Serialize());

            if (string.IsNullOrWhiteSpace(Entry.game.serverPassword))
                Initialize();
            else Send(Packet.New(PacketType.Password).Serialize());
        }

        private void Initialize()
        {
            authenticated = true;
            int[] startingPos = [game.mazes[(int)game.startingSeed].Player_.PlayerBlip[0], game.mazes[(int)game.startingSeed].Player_.PlayerBlip[1]];
            game.ModifyPlayerInfo(ID, (0, startingPos, startingPos, ID[0]));
            game.ModifyPlayerScores(ID, 0);
            Send(Packet.New(PacketType.Name).Serialize());
            Send(Packet.New(PacketType.Level, game.mazes[(int)game.startingSeed].Serialize(), string.Join(',', game.mazes[(int)game.startingSeed].Player_.PlayerBlip)).Serialize());
            Send(Packet.New(PacketType.Start).Serialize());
        }

        protected override void OnClose(CloseEventArgs e)
        {
            game.ModifyClientList(this, true);
            game.PlayerNames.TryGetValue(ID, out string? name);

            string message = $"Player \"{name ?? "Anonymous"}\" disconnected with reason \"{e.Reason}\"";

            server.mon.Push(message);
            Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());
            try
            {
                foreach (var player in game.PlayerInfo)
                    if (player.Value.Seed == game.PlayerInfo[ID].Seed && player.Key != ID)
                        Sessions.SendTo(Packet.New(PacketType.PeerDisconnect, $"{game.PlayerInfo[ID].Position[0]},{game.PlayerInfo[ID].Position[1]}", ID).Serialize(), player.Key);

                game.ModifyPlayerInfo(ID, remove: true);
                game.ModifyPlayerNames(ID, remove: true);
                game.ModifyPlayerScores(ID, remove: true);
            }
            catch (KeyNotFoundException) { }; // shhh
        }

        protected override void OnMessage(MessageEventArgs e)
        {
            Packet m = Packet.Deserialize(e.Data);

            switch (m.Type)
            {
                case PacketType.Password:
                    if (m.Body[0] == Entry.game.serverPassword)
                        Initialize();
                    else Send(Packet.New(PacketType.Password).Serialize());
                    break;
                case PacketType.NextLevel:
                    if (!authenticated)
                    {
                        Send(Packet.New(PacketType.Forbidden, "You cannot request levels right now").Serialize());
                        break;
                    }
                    int nextLevel = game.PlayerInfo[ID].Seed + 1;

                    Maze currentLevel = game.mazes[nextLevel - 1];

                    if (currentLevel.Level[game.PlayerInfo[ID].Position[0], game.PlayerInfo[ID].Position[1]] != 3)
                        break;

                    ChangeLevel(nextLevel);

                    string message = $"{game.PlayerNames[ID]} advanced to seed {nextLevel}";

                    server.mon.Push(message);
                    Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());

                    break;

                case PacketType.Move:
                    if (!authenticated)
                    {
                        Send(Packet.New(PacketType.Forbidden, "You cannot move right now.").Serialize());
                        break;
                    }
                    (int Seed, int[] Position, int[] OldPosition, char Mover) playerInfo = game.PlayerInfo[ID];

                    switch ((Player.Direction)int.Parse(m.Body[0]))
                    {
                        case Player.Direction.Left:
                            if (playerInfo.Position[0] > 0 && Player.CanMoveTo(game.mazes[playerInfo.Seed].Level[playerInfo.Position[0] - 1, playerInfo.Position[1]]))
                                game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0] - 1, playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            else game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            break;
                        case Player.Direction.Right:
                            if (playerInfo.Position[0] < game.mazes[playerInfo.Seed].Size - 1 && Player.CanMoveTo(game.mazes[playerInfo.Seed].Level[playerInfo.Position[0] + 1, playerInfo.Position[1]]))
                                game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0] + 1, playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            else game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            break;
                        case Player.Direction.Up:
                            if (playerInfo.Position[1] > 0 && Player.CanMoveTo(game.mazes[playerInfo.Seed].Level[playerInfo.Position[0], playerInfo.Position[1] - 1]))
                                game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1] - 1], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            else game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            break;
                        case Player.Direction.Down:
                            if (playerInfo.Position[1] < game.mazes[playerInfo.Seed].Size - 1 && Player.CanMoveTo(game.mazes[playerInfo.Seed].Level[playerInfo.Position[0], playerInfo.Position[1] + 1]))
                                game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1] + 1], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            else game.ModifyPlayerInfo(ID, (playerInfo.Seed, [playerInfo.Position[0], playerInfo.Position[1]], [playerInfo.Position[0], playerInfo.Position[1]], playerInfo.Mover));
                            break;
                    }

                    SendPlayer();

                    switch (game.mazes[playerInfo.Seed].Level[game.PlayerInfo[ID].Position[0], game.PlayerInfo[ID].Position[1]])
                    {
                        case 5:
                            game.ModifyPlayerScores(ID, game.PlayerScores[ID] + 1);
                            UpdateTile(playerInfo.Seed, game.PlayerInfo[ID].Position[0], game.PlayerInfo[ID].Position[1], 0);
                            Send(Packet.New(PacketType.Score, game.PlayerScores[ID].ToString()).Serialize());
                            break;
                    }

                    game.UpdateMazeEnemies(playerInfo.Seed, this);

                    break;
                case PacketType.Message:
                    if (!authenticated)
                    {
                        Send(Packet.New(PacketType.Forbidden, "You cannot send messages right now.").Serialize());
                        break;
                    }
                    server.mon.Push($"{game.PlayerNames[ID]}: {m.Body[0]}");
                    Sessions.Broadcast(Packet.New(PacketType.Message, $"{game.PlayerNames[ID]}: {m.Body[0]}").Serialize());
                    break;
                case PacketType.Name:
                    if (!authenticated)
                    {
                        Send(Packet.New(PacketType.Forbidden, "You cannot change your name right now.").Serialize());
                        break;
                    }

                    game.PlayerNames.TryGetValue(ID, out string? oldName);

                    string name = m.Body[0];
                    int num = 0;

                    if (!Server.IsValidName(name))
                    {
                        Send(Packet.New(PacketType.Message, "**red**The supplied name is invalid. Your name has not been changed.**white**").Serialize());
                        break;
                    }

                    while (game.PlayerNames.ContainsValue(name)) // players can't have the exact same name
                    {
                        num++;
                        name = $"{m.Body[0]}{num}";
                    }

                    game.ModifyPlayerNames(ID, name);
                    game.ModifyPlayerInfo(ID, (game.PlayerInfo[ID].Seed, game.PlayerInfo[ID].Position, game.PlayerInfo[ID].OldPosition, name[0]));

                    string message_ = $"Player {oldName ?? ID} renamed to {name}";

                    server.mon.Push(message_);
                    Send(Packet.New(PacketType.Name, name).Serialize());
                    Sessions.Broadcast(Packet.New(PacketType.Message, message_).Serialize());

                    break;
                case PacketType.GetPlayers:
                    if (!authenticated)
                    {
                        Send(Packet.New(PacketType.Forbidden, "You cannot request players right now.").Serialize());
                        break;
                    }

                    if (m.Body.Count > 0 && m.Body[0] == "list")
                    {
                        Send(Packet.New(PacketType.Message, $"\n**green**A list of players has been assembled\n{server.PlayerInfos()}").Serialize());
                        break;
                    }

                    foreach (var player in game.PlayerInfo)
                    {
                        if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                        {
                            Send(Packet.New(PacketType.PlayerPosition, $"{player.Value.Position[0]},{player.Value.Position[1]}", $"{player.Value.OldPosition[0]},{player.Value.OldPosition[1]}", player.Key, player.Value.Mover.ToString()).Serialize());
                        }
                    }
                    break;
            }
        }

        internal void UpdateTile(int seed, int x, int y, int newTile)
        {
            //Console.WriteLine($"Changing tile ({x}, {y}) in seed {seed} to {newTile}");

            game.UpdateMazeTile(seed, x, y, newTile);

            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                {
                    Sessions.SendTo(Packet.New(PacketType.UpdateTile, $"{x},{y}", newTile.ToString()).Serialize(), player.Key);
                }
            }
        }

        internal void ChangeLevel(int targetSeed, int? x = null, int? y = null)
        {

            Maze newLevel = game.NewLevel(targetSeed, game.startingLevelSize + (uint)Math.Abs(targetSeed - game.startingSeed) * game.levelSizeIncrement);

            Send(Packet.New(PacketType.Level, newLevel.Serialize(), string.Join(',', newLevel.Player_.PlayerBlip)).Serialize());
            Send(Packet.New(PacketType.Start).Serialize());

            int[] startingPos = [newLevel.Player_.PlayerBlip[0], newLevel.Player_.PlayerBlip[1]];
            long max = newLevel.Size - 1;

            if (max < x || x < 0 || max < y || y < 0)
            {
                x = null;
                y = null;
            }

            game.ModifyPlayerInfo(ID, (targetSeed, [x ?? startingPos[0], y ?? startingPos[1]], [x ?? startingPos[0], y ?? startingPos[1]], game.PlayerNames[ID][0]));

            SendPlayer();
        }

        internal void send(Packet packet)
        {
            Send(packet.Serialize());
        }

        private void SendPlayer()
        {
            // Broadcast the current connection's player to all other players on the same seed
            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                {
                    Sessions.SendTo(Packet.New(PacketType.PlayerPosition, $"{game.PlayerInfo[ID].Position[0]},{game.PlayerInfo[ID].Position[1]}", $"{game.PlayerInfo[ID].OldPosition[0]},{game.PlayerInfo[ID].OldPosition[1]}", ID, game.PlayerInfo[ID].Mover.ToString()).Serialize(), player.Key);
                }
            }
        }

        internal void Disconnect(string reason)
        {
            Close(0u, reason);
        }

    }
}