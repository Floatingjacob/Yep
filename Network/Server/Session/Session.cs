using System.Drawing;
using WebSocketSharp;
using WebSocketSharp.Server;
using Yep.Core;

namespace Yep.Network.Server.Session
{
    internal partial class Session(GameState game, Server server) : WebSocketBehavior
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
            {
                send(Packet.New(PacketType.Level, game.mazes[playerInfo.Seed].Serialize(), string.Join(',', playerInfo.Position)));
                game.Zombies[Token].Cancel();
                game.Zombies.Remove(Token, out _);
            }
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

        protected override async void OnClose(CloseEventArgs e)
        {
            game.ModifyClientList(this, true);
            game.PlayerNames.TryGetValue(Token ?? "", out string? name);

            string message = $"Player \"{name ?? ID}\" disconnected with reason \"{e.Reason}\"";

            server.mon.Push(message);

            Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());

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
                if (game.PlayerInfo[token].Seed == game.PlayerInfo[Token!].Seed && Token != token)
                    Sessions.SendTo(Packet.New(PacketType.PeerDisconnect, $"{game.PlayerInfo[Token!].Position.X},{game.PlayerInfo[Token!].Position.Y}", ID).Serialize(), game.Association[token]);
            }

            if ((CloseStatusCode)e.Code != CloseStatusCode.Normal)
            {
                int delay = 180000; // Three minutes

                CancellationTokenSource cts = new();
                Task wait = Task.Delay(delay, cts.Token);

                game.Zombies[Token] = cts;
                await wait.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                if (!wait.IsCanceled)
                {
                    server.mon.Push($"{name} has not reconnected after {delay / 1000} seconds. Removing...");
                    RemoveState(Token);
                }
                return;
            }

            try { RemoveState(Token); }
            catch (KeyNotFoundException) { }; // shhh
        }
        protected override void OnMessage(MessageEventArgs e)
        {
            Packet m = Packet.Deserialize(e.Data);

            switch (m.Type)
            {
                case PacketType.Password:
                    HandlePassword(m.Body);
                    break;
                case PacketType.Token:
                    HandleToken(m.Body);
                    break;
                case PacketType.NextLevel:
                    HandleNextLevel();
                    break;
                case PacketType.Move:
                    HandleMove(m.Body);
                    break;
                case PacketType.Message:
                    HandleMessage(m.Body);
                    break;
                case PacketType.Name:
                    HandleName(m.Body);
                    break;
                case PacketType.GetPlayers:
                    HandleGetPlayers(m.Body);
                    break;
                case PacketType.GetConfig:
                    HandleGetConfig();
                    break;
            }
        }

        internal void send(Packet packet) => Send(packet.Serialize());
        internal void Disconnect(string reason) => Close(0u, reason);
    }
}