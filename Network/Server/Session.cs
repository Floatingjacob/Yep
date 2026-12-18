using System.Drawing;
using WebSocketSharp;
using WebSocketSharp.Server;
using Yep.Core;

namespace Yep.Network.Server
{
    internal class Session(GameState game, Server server) : WebSocketBehavior
    {
        private bool authenticated = false;
        private TaskCompletionSource TokenReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal string Token = null!;

        protected override void OnOpen()
        {
            game.ModifyClientList(this, false);
            send(Packet.New(PacketType.ConnectionReceived, ID));

            if (string.IsNullOrWhiteSpace(Entry.game.serverPassword))
                Initialize();
            else send(Packet.New(PacketType.Password));
        }

        private async void Initialize()
        {
            authenticated = true;

            send(Packet.New(PacketType.Token));

            await TokenReceived.Task;

            if (game.PlayerInfo.TryGetValue(Token, out var playerInfo))
                send(Packet.New(PacketType.Level, game.mazes[playerInfo.Seed].Serialize(), string.Join(',', playerInfo.Position)));
            else
            {
                Point startingPos = game.mazes[(int)game.startingSeed].Entrance;
                game.ModifyPlayerInfo(Token, (0, startingPos, startingPos, ID[0]));
                game.ModifyPlayerScores(Token, 0);
                send(Packet.New(PacketType.Level, game.mazes[(int)game.startingSeed].Serialize(), string.Join(',', game.mazes[(int)game.startingSeed].Entrance)));
                send(Packet.New(PacketType.Name));
            }

            send(Packet.New(PacketType.Start));
        }

        protected override void OnClose(CloseEventArgs e)
        {
            game.ModifyClientList(this, true);
            game.PlayerNames.TryGetValue(Token ?? "", out string? name);

            string message = $"Player \"{name ?? "Anonymous"}\" disconnected with reason \"{e.Reason}\"";

            server.mon.Push(message);

            Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());

            if ((CloseStatusCode)e.Code != CloseStatusCode.Normal)
                return;

            try
            { 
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
                    if (game.PlayerInfo[token].Seed == game.PlayerInfo[Token!].Seed && Token != token)
                        Sessions.SendTo(Packet.New(PacketType.PeerDisconnect, $"{game.PlayerInfo[Token!].Position.X},{game.PlayerInfo[Token!].Position.Y}", ID).Serialize(), game.Association[token]);
                }
            
                game.Association!.Remove(Token, out _);
                game.ModifyPlayerInfo(Token!, remove: true);
                game.ModifyPlayerNames(Token!, remove: true);
                game.ModifyPlayerScores(Token!, remove: true);
            }
            catch (KeyNotFoundException) { }; // shhh
        }
        protected override void OnMessage(MessageEventArgs e)
        {
            Packet m = Packet.Deserialize(e.Data);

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
                        server.mon.Push($"**red**Received malformed password packet from \"{game.PlayerNames[Token]}\"");
                    break;
                case PacketType.Token:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot perform token operations right now"));
                        break;
                    }

                    Token ??= new Random().GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-)(*&^%$#@!~:/?.>,<", 16);

                    if (m.Body.Count == 1 && game.Association.TryGetValue(m.Body[0], out string? sessionId) && !Sessions.ActiveIDs.Contains(sessionId))
                        Token = m.Body[0];
                    else
                    {
                        game.PlayerNames.TryGetValue(Token, out string? name_);
                        server.mon.Push($"Received invalid token packet from {name_ ?? ID}");
                    }

                    send(Packet.New(PacketType.Token, Token));
                    game.Association[Token] = ID;
                    TokenReceived.TrySetResult();
                    break;
                case PacketType.NextLevel:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot request levels right now"));
                        break;
                    }
                    int nextLevel = game.PlayerInfo[Token].Seed + 1;

                    Maze currentLevel = game.mazes[nextLevel - 1];

                    if (currentLevel.Level[game.PlayerInfo[Token].Position.X, game.PlayerInfo[Token].Position.Y] != Tile.TileType.Exit)
                        break;

                    ChangeLevel(nextLevel);

                    string message = $"{game.PlayerNames[Token]} advanced to seed {nextLevel}";

                    server.mon.Push(message);

                    Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());

                    break;

                case PacketType.Move:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot move right now."));
                        break;
                    }
                    (int Seed, Point Position, Point OldPosition, char Mover) playerInfo = game.PlayerInfo[Token];

                    Point direction = new(0, 0);

                    if (m.Body.Count <= 0 || !int.TryParse(m.Body[0], out int directionInt))
                    {
                        server.mon.Push($"**red**Received malformed movement packet from \"{game.PlayerNames[Token]}\"");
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

                        if (game.PlayerScores[Token] >= game.enemyPointPentalty)
                        {
                            game.ModifyPlayerScores(Token, game.PlayerScores[Token] - game.enemyPointPentalty);
                            send(Packet.New(PacketType.Score, game.PlayerScores[Token].ToString()));
                        }
                        else
                        {
                            string message__ = $"{game.PlayerNames[Token]} was found by an enemy and sent to seed {Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty)}";
                            server.mon.Push(message__);
                            send(Packet.New(PacketType.Message, message__));
                            ChangeLevel(Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty));
                            break;
                        }
                    }

                    if (Player.CanMoveTo(targetTile))
                        game.ModifyPlayerInfo(Token, (playerInfo.Seed, newPos, playerInfo.Position, playerInfo.Mover));
                    else game.ModifyPlayerInfo(Token, (playerInfo.Seed, playerInfo.Position, playerInfo.Position, playerInfo.Mover));

                    SendPlayer();

                    switch (game.mazes[playerInfo.Seed].Level[game.PlayerInfo[Token].Position.X, game.PlayerInfo[Token].Position.Y])
                    {
                        case Tile.TileType.Point:
                            game.ModifyPlayerScores(Token, game.PlayerScores[Token] + 1);
                            UpdateTile(playerInfo.Seed, game.PlayerInfo[Token].Position, Tile.TileType.Path);
                            send(Packet.New(PacketType.Score, game.PlayerScores[Token].ToString()));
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
                        server.mon.Push($"{game.PlayerNames[Token]}: {m.Body[0]}");
                        Sessions.Broadcast(Packet.New(PacketType.Message, $"{game.PlayerNames[Token]}: {m.Body[0]}").Serialize());

                    }
                    else server.mon.Push($"**red**Received malformed message packet from \"{game.PlayerNames[Token]}\"");
                    break;
                case PacketType.Name:
                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot change your name right now."));
                        break;
                    }

                    if (m.Body.Count <= 0)
                    {
                        server.mon.Push($"**red**Received malformed name packet from \"{game.PlayerNames[Token]}\"");
                        break;
                    }

                    game.PlayerNames.TryGetValue(Token, out string? oldName);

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

                    game.ModifyPlayerNames(Token, name);
                    game.ModifyPlayerInfo(Token, (game.PlayerInfo[Token].Seed, game.PlayerInfo[Token].Position, game.PlayerInfo[Token].OldPosition, name[0]));

                    string message_ = $"Player {oldName ?? ID} renamed to {name}";

                    server.mon.Push(message_);
                    send(Packet.New(PacketType.Name, name));
                    Sessions.Broadcast(Packet.New(PacketType.Message, message_).Serialize());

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
                        else server.mon.Push($"**red**Received malformed get players packet from \"{game.PlayerNames[Token]}\"");
                        break;
                    }

                    foreach (var player in game.PlayerInfo)
                    {
                        if (player.Value.Seed == game.PlayerInfo[Token].Seed)
                        {
                            send(Packet.New(PacketType.PlayerPosition, $"{player.Value.Position.X},{player.Value.Position.Y}", $"{player.Value.OldPosition.X},{player.Value.OldPosition.Y}", game.Association[player.Key], player.Value.Mover.ToString()));
                        }
                    }
                    break;
                case PacketType.GetConfig:

                    if (!authenticated)
                    {
                        send(Packet.New(PacketType.Forbidden, "You cannot request the server configuration right now."));
                        break;
                    }

                    send(Packet.New(PacketType.Message, Server.GetConfig(true)));
                    break;
            }
        }


        internal void UpdateTile(int seed, Point target, Tile.TileType newTile)
        {
            game.UpdateMazeTile(seed, target.X, target.Y, newTile);

            foreach (var player in game.PlayerInfo)
            {
                if (player.Value.Seed == game.PlayerInfo[Token].Seed)
                {
                    Sessions.SendTo(Packet.New(PacketType.UpdateTile, $"{target.X},{target.Y}", ((int)newTile).ToString()).Serialize(), game.Association[player.Key]);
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

            game.ModifyPlayerInfo(Token, (targetSeed, new Point(x ?? startingPos.X, y ?? startingPos.Y), new Point(x ?? startingPos.X, y ?? startingPos.Y), game.PlayerNames[Token][0]));

            SendPlayer();
        }

        internal void send(Packet packet) => Send(packet.Serialize());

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

        internal void Disconnect(string reason) => Close(0u, reason);
        

    }
}