using System.Drawing;
using System.Security.Authentication;
using WebSocketSharp;
using Yep.Core;
using Yep.Core.Configuration;

namespace Yep.Network.Client
{
    internal partial class Client(string url, params string[] protocols) : WebSocket(url, protocols)
    {
        private Menu menu = new();
        internal string Name = "Anonymous";
        internal bool PauseMenuOpen = false;
        internal Monitor Mon = null!;
        private Task inputLoop = null!;
        internal Commands commands = null!;
        private TaskCompletionSource sessionEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource cts = null!;

        internal async Task Initialize(string? autoPassword = null)
        {
            cts = new();
            Mon = new(cts.Token, client: this);
            receivedThumbprint = null!;
            savedThumbprint = null!;
            commands = new(this, Mon);

            commands.RegisterAll();
            
            if (autoPassword != null)
                Password = autoPassword;

            Score = 0;
            Level = new Tile.TileType[,] { };

            Menu.Screen paused = menu.CreateScreen(-1, Entry.header + " Paused");
            paused.AddOptions(
                (() => $"Score: {Score}", -1, null),
                (() => "Resume", -1, async () => { Draw(); return false; }),
                (() => "Open monitor", -1, async () => { await Mon.Open(); return true; }),
                (() => "Exit to main menu", -1, async () => { Close(CloseStatusCode.Normal, "Exiting to main menu"); return false; }));

            Menu.Screen password = menu.CreateScreen(0, Entry.header + "This server is password protected.\n What do you do?");
            password.AddOptions(
                (() => "Attempt password", 0, async () => {send(Packet.New(PacketType.Password, PasswordPrompt())); return false; }),
                (() => "Run away", 0, async () => { Close(CloseStatusCode.Normal, "Couldn't guess password"); cts.Cancel(); return false; }));

            Menu.Screen newServer = menu.CreateScreen(1, Entry.header + " It appears you are connecting to this server for the first time.\nIf you know the server's thumbprint, please ensure it matches the received thumbprint\nbefore accepting (for security).\n If you are unsure what the server's thumbprint is, ask the server host to\nrun \"thumbprint\" in the server's console and send you the output.\n If you don't care about the server's thumbprint, just hit \"Accept and connect\"");
            newServer.AddOptions(
                (() => $"View received thumbprint", 1, () => { Console.Clear(); c.colorPrint($"**cyan**{Entry.header} Received thumbprint: **dgray**{receivedThumbprint}\n\n**cyan**Press enter to go back..."); Console.ReadLine(); return Task.FromResult(true); }),
                (() => "Accept and connect", 1, () => { return Task.FromResult(false); }),
                (() => "Reject and disconnect", 1, () => { Close(CloseStatusCode.ProtocolError, "Rejected server thumbprint"); return Task.FromResult(false); }));

            Menu.Screen thumbprintChanged = menu.CreateScreen(2, Entry.header + " The server you tried connecting to has provided a thumbprint that is different from the one that\nwas saved on the first connection.\n An attacker may be attempting to impersonate the server.\n It is possible (though unlikely) that the actual server's thumbprint has changed.\n Ask the server host to run \"thumbprint\" in the server's console and send you the output.\n If the received thumbprint matches the server's actual thumbprint, select \"Accept and continue\"");
            thumbprintChanged.AddOptions(
                (() => $"View Received thumbprint", 2, () => { Console.Clear(); c.colorPrint($"**cyan**{Entry.header} Received thumbprint: **dgray**{receivedThumbprint}\n\n**cyan**Press enter to go back..."); Console.ReadLine(); return Task.FromResult(true); }),
                (() => $"View Saved thumbprint", 2, () => { Console.Clear(); c.colorPrint($"**cyan**{Entry.header} Saved thumbprint: **dgray**{savedThumbprint}\n\n**cyan**Press enter to go back..."); Console.ReadLine(); return Task.FromResult(true); }),
                (() => "Accept and connect", 2, () => { savedThumbprint = receivedThumbprint; return Task.FromResult(false); }),
                (() => "Reject and disconnect", 2, () => { Close(CloseStatusCode.ProtocolError, "Rejected server thumbprint"); return Task.FromResult(false); }));
            
            Log.Output = (logData, filePath) => Mon?.Push($"**dgray**[Websocket {logData.Level}] {logData.Message}**white**");
            
            SslConfiguration.EnabledSslProtocols = SslProtocols.None;
            SslConfiguration.ServerCertificateValidationCallback = verifyServerCert;
            OnMessage += onMessage;
            OnClose += onClose; 

#pragma warning disable CS4014
            Task.Run(Connect); // I want my beeping dots
#pragma warning restore CS4014

            Console.Clear();

            c.colorPrint($"**cyan**{Entry.header} Connecting to server", false);

            int time = 0;
            
            while (ReadyState == WebSocketState.Connecting && receivedThumbprint == null)
            {
                if (time >= 20) // 10ish seconds
                {
                    Close(CloseStatusCode.Normal, "Connection timed out.");
                    sessionEnded.TrySetResult();
                    break;
                }

                Sound.Beep((700, 0.05));
                Console.Write('.');
                time++;
                await Task.Delay(500);
            }
           
            await sessionEnded.Task; 
        }

        private async void onClose(object? sender, CloseEventArgs e)
        {
            cts.Cancel();
            Mon = null!;

            if (e.WasClean)
                File.Delete(Configuration.PathTo("last.token"));

            Console.CursorVisible = false; // In case the monitor was open
            Console.Clear();

            c.colorPrintln($"**cyan**{Entry.header}\nDisconnected: **yellow**{e.Reason}\n\n**white**Press enter to return to the main menu...");
            Console.ReadLine();
            Sound.Beep((600, 0.1), (800, 0.1));
            sessionEnded.TrySetResult();
        }

        private async void onMessage(object? sender, MessageEventArgs e)
        {
            Packet message = Packet.Deserialize(e.Data);

            switch (message.Type)
            {
                case PacketType.ConnectionReceived:
                    HandleConnectionReceived(message.Body);
                    break;
                case PacketType.Token:
                    HandleToken(message.Body);
                    break;
                case PacketType.Password:
                    HandlePassword();
                    break;
                case PacketType.Name:
                    HandleName(message.Body);
                    break;
                case PacketType.Level:
                    HandleLevel(message.Body);
                    break;
                case PacketType.Forbidden:
                    HandleForbidden(message.Body);
                    break;
                case PacketType.Start:
                    HandleStart();
                    break;
                case PacketType.PlayerPosition:
                    HandlePlayerPosition(message.Body);
                    break;
                case PacketType.UpdateTile:
                    HandleUpdateTile(message.Body);
                    break;
                case PacketType.Score:
                    HandleScore(message.Body);
                    break;
                case PacketType.PeerDisconnect:
                    HandlePeerDisconnect(message.Body);
                    break;
                case PacketType.Message:
                    HandleMessage(message.Body);
                    break;
            }
        }

        private void InputLoop(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ConsoleKey key = Console.ReadKey(true).Key;
                switch (key)
                {
                    case ConsoleKey.LeftArrow:
                        send(Packet.New(PacketType.Move, ((int)Player.Direction.Left).ToString()));
                        break;
                    case ConsoleKey.RightArrow:
                        send(Packet.New(PacketType.Move, ((int)Player.Direction.Right).ToString()));
                        break;
                    case ConsoleKey.UpArrow:
                        send(Packet.New(PacketType.Move, ((int)Player.Direction.Up).ToString()));
                        break;
                    case ConsoleKey.DownArrow:
                        send(Packet.New(PacketType.Move, ((int)Player.Direction.Down).ToString()));
                        break;
                    case ConsoleKey.Escape:
                        PauseMenuOpen = true;
                        Sound.Beep((600, 0.1), (800, 0.1));
                        menu.Navigate(-1).Wait(cancellationToken);
                        PauseMenuOpen = false;
                        break;
                }
            }
        }

        internal void send(Packet packet)
        {
            Send(packet.Serialize());
        }
    }
}
