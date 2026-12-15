using System.Net;
using System.Net.Sockets;
using WebSocketSharp.Server;
using Yep.Core.Configuration;

namespace Yep.Network.Server
{
    internal class Server
    {
        internal WebSocketServer wssv = null!;
        internal Monitor mon = null!;
        internal Commands commands = null!;
        internal CancellationTokenSource cts = null!;
        internal Dictionary<string, Session> ActiveSessions = [];
        internal bool Multiplayer = true;
        internal int port = 9450;

        internal async Task Host(bool multiplayer)
        {
            string address;
            Multiplayer = multiplayer;

            cts = new();
            mon = new(cts.Token, this);

            commands = new(this, Entry.game);
            commands.RegisterAll();

            if (multiplayer)
                address = $"ws://0.0.0.0:{port}";
            else
            {
                port = GetPort();
                address = $"ws://127.0.0.1:{port}";
            }

            wssv = new(address);
            wssv.AddWebSocketService("/", () => new Session(Entry.game, this));

            Entry.game.ClearMazes();

            Entry.game.NewLevel((int)Entry.game.startingSeed, Entry.game.startingLevelSize);

            wssv.Log.Level = WebSocketSharp.LogLevel.Error;
            wssv.Log.Output = (logData, filePath) =>
            {
                mon.Push($"**dgray**[Websocket {logData.Level} error] {logData.Message}**white**");
            };
            wssv.Start();
            
            Console.Clear();
            if (multiplayer)
                mon.Push($"**green**Server started on port {port}! Password is **dgreen**\"{Entry.game.serverPassword}\"\n**yellow**Type \"join\" to start playing.**white**");
            else
            {
                mon.Push($"**green**Server started!\n**yellow**Type \"join\" to start playing, if a new window hasn't already appeared.**white**");
                commands.TryRun("join");
            }
            await mon.Open();
        }
        
        internal void SetPassword()
        {
            Console.Clear();

            c.colorPrint($"**cyan**{Entry.header} Choose a password (empty for none)\n**yellow**> **red**", false);

            Entry.game.serverPassword = Console.ReadLine() ?? "";

            Console.Clear();
        }

        static internal bool IsValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            if (name.Length <= 0) return false;
            if (name.Length >= 20) return false;
            return true;
        }

        internal string PlayerInfos()
        {
            string result = "";
            foreach(var kv in Entry.game.PlayerNames.OrderBy(k => k.Value))
            {
                var playerInfo = Entry.game.PlayerInfo[kv.Key];
                result += $"\n**yellow**{kv.Value}\n  **gray**Score: **yellow**{Entry.game.PlayerScores[kv.Key]}\n  **gray**Seed: **yellow**{playerInfo.Seed}**white**\n  **gray**Mover: **yellow**\"{playerInfo.Mover}\"";
            }
            return result;
        }

        internal int GetPort()
        {
            TcpListener listener = new(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        internal string GetConfig(bool hideSensitive)
        {
            string result = "\n";

            foreach (Configuration.Category key in Configuration.Options.Keys)
            {
                result += $"**yellow**[{key}]**white**\n";

                foreach (Configuration.ConfigOption option in Configuration.Options[key])
                {
                    if (hideSensitive && option.Sensitive) // Don't send passwords and shiz
                        continue;
                    result += $"**gray**{option.Id}=**yellow**{option.Get()}**white**\n";
                }
            }
            return result;
        }

    }
}
