using System.Drawing;
using WebSocketSharp;
using Yep.Core;

namespace Yep.Network.Server
{
    internal class Session(GameState game, Server server) : Secure
    {
        bool authenticated = false;

        protected override void OnOpen()
        {
            MessageReady += messageReady;
            OnSecure += onSecure;

            server.ActiveSessions[ID] = this;

            base.OnOpen();
        }

        private void onSecure(object? sender, EventArgs e)
        {
            game.ModifyClientList(this, false);
            send(Packet.New(PacketType.ConnectionReceived, ID));

            if (string.IsNullOrWhiteSpace(Entry.game.serverPassword))
                Initialize();
            else send(Packet.New(PacketType.Password));
        }

        private void Initialize()
        {
            authenticated = true;
            Point startingPos = game.mazes[(int)game.startingSeed].Entrance;
            game.ModifyPlayerInfo(ID, (0, startingPos, startingPos, ID[0]));
            game.ModifyPlayerScores(ID, 0);
            send(Packet.New(PacketType.Name));
            send(Packet.New(PacketType.Level, game.mazes[(int)game.startingSeed].Serialize(), string.Join(',', game.mazes[(int)game.startingSeed].Entrance)));
            send(Packet.New(PacketType.Start));
        }

        protected override void OnClose(CloseEventArgs e)
        {
            game.ModifyClientList(this, true);
            game.PlayerNames.TryGetValue(ID, out string? name);

            string message = $"Player \"{name ?? "Anonymous"}\" disconnected with reason \"{e.Reason}\"";

            server.mon.Push(message);

            foreach (Session session in server.ActiveSessions.Values)
                session.send(Packet.New(PacketType.Message, message));

            try
            {
                foreach (var player in game.PlayerInfo)
                    if (player.Value.Seed == game.PlayerInfo[ID].Seed && player.Key != ID)
                        Sessions.SendTo(server.ActiveSessions[player.Key].GetSecurePacket(Packet.New(PacketType.PeerDisconnect, $"{game.PlayerInfo[ID].Position.X},{game.PlayerInfo[ID].Position.Y}", ID).Serialize()), player.Key);

                server.ActiveSessions.Remove(ID);
                game.ModifyPlayerInfo(ID, remove: true);
                game.ModifyPlayerNames(ID, remove: true);
                game.ModifyPlayerScores(ID, remove: true);
            }
            catch (KeyNotFoundException) { }; // shhh
        }

        private void messageReady(object? sender, string e)
        {

            Packet m = Packet.Deserialize(e);

            switch (m.Type)
            {
                case PacketType.Password:
                    if (m.Body.Count > 0)
                    {
                        if (m.Body[0] == Entry.game.serverPassword)
                            Initialize();
                        else send(Packet.New(PacketType.Password));
                    }
                    else
                        server.mon.Push($"**red**Received malformed password packet from \"{game.PlayerNames[ID]}\"");
                    break;
                case PacketType.NextLevel:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot request levels right now"));
                        break;
                    }
                    int nextLevel = game.PlayerInfo[ID].Seed + 1;

                    Maze currentLevel = game.mazes[nextLevel - 1];

                    if (currentLevel.Level[game.PlayerInfo[ID].Position.X, game.PlayerInfo[ID].Position.Y] != Tile.TileType.Exit)
                        break;

                    ChangeLevel(nextLevel);

                    string message = $"{game.PlayerNames[ID]} advanced to seed {nextLevel}";

                    server.mon.Push(message);

                    foreach (Session session in server.ActiveSessions.Values)
                        session.send(Packet.New(PacketType.Message, message));

                    break;

                case PacketType.Move:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot move right now."));
                        break;
                    }
                    (int Seed, Point Position, Point OldPosition, char Mover) playerInfo = game.PlayerInfo[ID];

                    Point direction = new(0, 0);

                    if (m.Body.Count <= 0 || !int.TryParse(m.Body[0], out int directionInt))
                    {
                        server.mon.Push($"**red**Received malformed movement packet from \"{game.PlayerNames[ID]}\"");
                        break;
                    }

                    switch ((Player.Direction)directionInt)
                    {
                        case Player.Direction.Left:
                            direction = new(-1, 0);
                            break;
                        case Player.Direction.Right:
                            direction = new(1, 0);
                            break;
                        case Player.Direction.Up:
                            direction = new(0, -1);
                            break;
                        case Player.Direction.Down:
                            direction = new(0, 1);
                            break;
                    }

                    Point newPos = new(playerInfo.Position.X + direction.X, playerInfo.Position.Y + direction.Y);

                    if (!game.mazes[playerInfo.Seed].HasTile(newPos))
                        break;

                    Tile.TileType targetTile = game.mazes[playerInfo.Seed].Level[newPos.X, newPos.Y];

                    if (targetTile == Tile.TileType.Enemy)
                    {   // If the player moves into an enemy, they lose 10 points or get sent back to the previous seed if they don't have enough points

                        foreach (Enemy enemy in game.mazes[playerInfo.Seed].Enemies)
                        {
                            // Remove enemy regardless of how many points the player has, so it can't spawn camp the player
                            if (enemy.Position == newPos)
                            {
                                game.mazes[playerInfo.Seed].Enemies.Remove(enemy);
                                break;
                            }
                        }

                        UpdateTile(playerInfo.Seed, newPos, Tile.TileType.Path);

                        if (game.PlayerScores[ID] >= game.enemyPointPentalty)
                        {
                            game.ModifyPlayerScores(ID, game.PlayerScores[ID] - game.enemyPointPentalty);
                            send(Packet.New(PacketType.Score, game.PlayerScores[ID].ToString()));
                        }
                        else
                        {
                            string message__ = $"{game.PlayerNames[ID]} was found by an enemy and sent to seed {Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty)}";
                            server.mon.Push(message__);
                            send(Packet.New(PacketType.Message, message__));
                            ChangeLevel(Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty));
                            break;
                        }
                    }

                    if (Player.CanMoveTo(targetTile))
                        game.ModifyPlayerInfo(ID, (playerInfo.Seed, newPos, playerInfo.Position, playerInfo.Mover));
                    else game.ModifyPlayerInfo(ID, (playerInfo.Seed, playerInfo.Position, playerInfo.Position, playerInfo.Mover));

                    SendPlayer();

                    switch (game.mazes[playerInfo.Seed].Level[game.PlayerInfo[ID].Position.X, game.PlayerInfo[ID].Position.Y])
                    {
                        case Tile.TileType.Point:
                            game.ModifyPlayerScores(ID, game.PlayerScores[ID] + 1);
                            UpdateTile(playerInfo.Seed, game.PlayerInfo[ID].Position, Tile.TileType.Path);
                            send(Packet.New(PacketType.Score, game.PlayerScores[ID].ToString()));
                            break;
                    }

                    game.UpdateMazeEnemies(playerInfo.Seed, this);

                    break;
                case PacketType.Message:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot send messages right now."));
                        break;
                    }

                    if (m.Body.Count > 0)
                    {
                        server.mon.Push($"{game.PlayerNames[ID]}: {m.Body[0]}");

                        foreach (Session session in server.ActiveSessions.Values)
                            session.send(Packet.New(PacketType.Message, $"{game.PlayerNames[ID]}: {m.Body[0]}"));

                    }
                    else server.mon.Push($"**red**Received malformed message packet from \"{game.PlayerNames[ID]}\"");
                    break;
                case PacketType.Name:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot change your name right now."));
                        break;
                    }

                    if (m.Body.Count <= 0)
                    {
                        server.mon.Push($"**red**Received malformed name packet from \"{game.PlayerNames[ID]}\"");
                        break;
                    }

                    game.PlayerNames.TryGetValue(ID, out string? oldName);

                    string name = m.Body[0];
                    int num = 0;

                    if (!Server.IsValidName(name))
                    {
                        send(Packet.New(PacketType.Message, "**red**The supplied name is invalid. Your name has not been changed.**white**"));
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
                    send(Packet.New(PacketType.Name, name));

                    foreach (Session session in server.ActiveSessions.Values)
                        session.send(Packet.New(PacketType.Message, message_));

                   // Sessions.Broadcast(Packet.New(PacketType.Message, message_).Serialize());

                    break;
                case PacketType.GetPlayers:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot request players right now."));
                        break;
                    }

                    if (m.Body.Count > 0)
                    {
                        if (m.Body[0] == "list")
                            send(Packet.New(PacketType.Message, $"\n**green**A list of players has been assembled\n{server.PlayerInfos()}"));
                        else server.mon.Push($"**red**Received malformed get players packet from \"{game.PlayerNames[ID]}\"");
                        break;
                    }

                    foreach (var player in game.PlayerInfo)
                    {
                        if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                        {
                            send(Packet.New(PacketType.PlayerPosition, $"{player.Value.Position.X},{player.Value.Position.Y}", $"{player.Value.OldPosition.X},{player.Value.OldPosition.Y}", player.Key, player.Value.Mover.ToString()));
                        }
                    }
                    break;
                case PacketType.GetConfig:

                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot request the server configuration right now."));
                        break;
                    }

                    send(Packet.New(PacketType.Message, server.GetConfig(true)));
                    break;
            }
        }


        internal void UpdateTile(int seed, Point target, Tile.TileType newTile)
        {
            game.UpdateMazeTile(seed, target.X, target.Y, newTile);

            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                {
                    Sessions.SendTo(server.ActiveSessions[player.Key].GetSecurePacket(Packet.New(PacketType.UpdateTile, $"{target.X},{target.Y}", ((int)newTile).ToString()).Serialize()), player.Key);
                }
            }
        }

        internal void ChangeLevel(int targetSeed, int? x = null, int? y = null)
        {

            Maze newLevel = game.NewLevel(targetSeed, game.startingLevelSize + (uint)Math.Abs(targetSeed - game.startingSeed) * game.levelSizeIncrement);

            send(Packet.New(PacketType.Level, newLevel.Serialize(), string.Join(',', newLevel.Entrance)));
            send(Packet.New(PacketType.Start));

            Point startingPos = newLevel.Entrance;

            long max = newLevel.Size - 1;

            if (max < x || x < 0 || max < y || y < 0)
            {
                x = null;
                y = null;
            }

            game.ModifyPlayerInfo(ID, (targetSeed, new Point(x ?? startingPos.X, y ?? startingPos.Y), new Point(x ?? startingPos.X, y ?? startingPos.Y), game.PlayerNames[ID][0]));

            SendPlayer();
        }

        internal void send(Packet packet)
        {
            Send(GetSecurePacket(packet.Serialize()));
        }

        private void SendPlayer()
        {
            // Broadcast the current connection's player to all other players on the same seed
            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[ID].Seed)
                {
                    Sessions.SendTo(server.ActiveSessions[player.Key].GetSecurePacket(Packet.New(PacketType.PlayerPosition, $"{game.PlayerInfo[ID].Position.X},{game.PlayerInfo[ID].Position.Y}", $"{game.PlayerInfo[ID].OldPosition.X},{game.PlayerInfo[ID].OldPosition.Y}", ID, game.PlayerInfo[ID].Mover.ToString()).Serialize()), player.Key);
                }
            }
        }

        internal void Disconnect(string reason)
        {
            Close(0u, reason);
        }

    }
}