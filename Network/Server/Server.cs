using WebSocketSharp.Server;

namespace Yep.Network.Server
{
    internal class Server
    {
        internal WebSocketServer wssv = null!;
        internal Monitor mon = null!;
        internal Commands commands = null!;
        internal CancellationTokenSource cts = null!;
        
        internal async Task Host(int port = 9450)
        {
            cts = new();
            mon = new(cts.Token, this);

            commands = new(this, Entry.game);
            commands.RegisterAll();

            wssv = new($"ws://0.0.0.0:{port}");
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
            mon.Push($"**green**Server started! Password is **dgreen**\"{Entry.game.serverPassword}\"\n**yellow**Type \"join\" to start playing.**white**");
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

    }
}
