using System.Diagnostics;
using System.Security.Cryptography;
using Yep.Core;

namespace Yep.Network.Server
{
    internal class Commands(Server server, GameState game)
    {
        CommandHandler cmh = new(server.mon);
        public void RegisterAll()
        {
            cmh.RegisterCommands(
                new("stop", "Shuts down the server.", (args) => { Stop(); return Task.CompletedTask; }),
                new("join", "Joins the server in a new instance.", async (args) => Join()),
                new("suck", "Teleports all players to the specified seed.", (args) => { Suck(args); return Task.CompletedTask; }, ["destination seed"], ["destination x", "destination y"]),
                new("password", "Returns the password if ran without an argument, otherwise changes the password.", (args) => { Password(args); return Task.CompletedTask; }, OptionalArguments: ["\"password\""]),
                new("clear", "Clears the monitor's output and history.", (args) => { server.mon.Clear(); return Task.CompletedTask; }),
                new("kick", "Disconnects the chosen player with an optional given reason.", async (args) => { Kick(args); }, ["player name"], ["reason"]),
                new("list", "Displays the name, seed, score, and mover of all connected players.", (args) => { server.mon.Push($"\n**green**A list of players has been assembled\n{server.PlayerInfos()}**white**"); return Task.CompletedTask; }),
                new("config", "Displays the server's current configuration.", (args) => { server.mon.Push(Server.GetConfig(false)); return Task.CompletedTask; }),
                new("thumbprint", "Displays the server's thumbprint.", (args) => { server.mon.Push($"\n**green**Server thumbprint: **dgreen**{Convert.ToHexString(SHA256.HashData(server.GetCertificate().GetPublicKey()))}**white**"); return Task.CompletedTask; }));
        }

        public async Task<bool> TryRun(string commandString) => await cmh.Dispatch(commandString);
        
        private void Password(List<string> args)
        {
            if (args.Count > 0)
            {
                Entry.game.serverPassword = args[0];
                server.mon.Push($"\n**green**Server password is now \"{Entry.game.serverPassword ?? ""}\"**white**");
            }
            else server.mon.Push($"\nThe server password is **red**\"{Entry.game.serverPassword ?? ""}\"**white**");
        }

        private void Stop()
        {
            server.mon.Push("\n**cyan**Disconnecting all clients and shutting down server...**white**");
            foreach (Session.Session client in game.Clients.ToArray())
                client.Disconnect("Server shutting down");

            server.wssv.Stop();
            server.mon.Push("\n**green**Server stopped!\n\n**cyan**Press any key to return to the main menu...**white**");
            server.cts.Cancel();
            Console.ReadKey();
        }

        private void Kick(List<string> args)
        {
            foreach (var kv in game.PlayerNames)
            {
                if (kv.Value == args[0])
                {
                    foreach (Session.Session client in game.Clients)
                    {
                        if (client.Token == kv.Key)
                        {
                            if (args.Count == 2)
                            {
                                client.Disconnect(args[1]);
                                server.mon.Push($"\nKicked \"{args[0]}\" with reason \"{args[1]}\"");
                            }
                            else
                            {
                                client.Disconnect("Kicked");
                                server.mon.Push($"Kicked \"{args[0]}\"");
                            }
                            return;
                        }
                    }
                }
            }
            server.mon.Push("\n**red**Player not found**white**");
        }

        private void Suck(List<string> args)
        {
            if (args.Count == 1)
            {
                if (int.TryParse(args[0], out int seed))
                {
                    string message = $"**green**\nAll players were sent to seed {seed}**white**";

                    foreach (Session.Session client in game.Clients)
                    {

                        client.send(Packet.New(PacketType.Message, message));
                        client.ChangeLevel(seed);
                    }
                    server.mon.Push(message);
                }
                else
                    server.mon.Push("\n**red**All arguments must be valid whole numbers**white**");
                return;
            }

            if (args.Count == 2)
            {
                server.mon.Push("\n**red**You must supply both an X and a Y value if you wish to choose a destination tile**white**");
                return;
            }

            if (args.Count == 3)
            {

                if (int.TryParse(args[0], out int seed) && int.TryParse(args[1], out int x) && int.TryParse(args[2], out int y))
                {
                    long max = (game.startingLevelSize + Math.Abs(seed - game.startingSeed) * game.levelSizeIncrement) - 1;

                    if (max < x || x < 0 || max < y || y < 0)
                    {
                        server.mon.Push("\n**red**The destination tile is out of bounds.**white**");
                        return;
                    }

                    string message = $"\n**green**All players were sent to position ({x}, {y}) on seed {seed}**white**";
                    foreach (Session.Session client in game.Clients)
                    {

                        client.send(Packet.New(PacketType.Message, message));
                        client.ChangeLevel(seed, x, y);
                    }

                    server.mon.Push(message);
                }
                else
                    server.mon.Push("\n**red**All arguments must be valid whole numbers**white**");
                return;
            }
        }
        private Process p = new();
        private void Join()
        {
            if (!OperatingSystem.IsWindows())
            {
                server.mon.Push("\n**dyellow**Your platform does not currently support using the JOIN command.**yellow**\nPlease manually launch a separate instance and enter \"localhost\" as the ip.**white**");
                return;
            }
            string path = Path.GetFullPath(Environment.GetCommandLineArgs()[0]);

#if DEBUG
            if (path.Contains(".dll")) // Only for development
                path = path.Replace(".dll", ".exe");
#endif

            try
            {
                if (!p.HasExited)
                {
                    server.mon.Push("\n**red**You already have a client instance running. Please close it before trying to join again.**white**");
                    return;
                }
            }
            catch (InvalidOperationException)
            { } // Do nothing bc the process isn't running.

            ProcessStartInfo psi = new() { FileName = path, UseShellExecute = true };

            psi.ArgumentList.Add($"127.0.0.1:{server.port}");
            psi.ArgumentList.Add(Entry.game.serverPassword);
            psi.ArgumentList.Add("Host");

            p = new() { StartInfo = psi };

            server.mon.Push("\nJoining server in new instance...");

            p.Start();

        }
    }
}
