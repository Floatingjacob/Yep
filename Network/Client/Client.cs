using System.Drawing;
using WebSocketSharp;
using Yep.Core;
using Yep.Core.Configuration;

namespace Yep.Network.Client
{
    internal class Client(string url, params string[] protocols) : Secure(url, protocols)
    {
        private Tile.TileType[,] Level = new Tile.TileType[,] { };
        private Point Position = new(0, 0);
        private Dictionary<Point, List<(string ID, char Mover)>> RemotePlayersOnTile = new();
        private string ID = null!;
        private int Score = 0;
        private Menu menu = new();
        internal string Name = "Anonymous";
        private string? Password;
        private bool PauseMenuOpen = false;
        private Task inputLoop = null!;
        internal Commands commands = null!;
        private TaskCompletionSource sessionEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource cts = null!;

        internal async Task Initialize(string? autoPassword = null)
        {
            cts = new();
            Mon = new(cts.Token, client: this);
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

            // OnMessage += onMessage;
            MessageReady += messageReady;
            OnClose += onClose;

#pragma warning disable CS4014
            Task.Run(Connect); // I want my beeping dots
#pragma warning restore CS4014

            Console.Clear();

            c.colorPrint($"**cyan**{Entry.header} Connecting to server", false);

            int time = 0;
            
            while (ReadyState == WebSocketState.Connecting)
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

            Console.CursorVisible = false; // In case the monitor was open
            Console.Clear();

            c.colorPrintln($"**cyan**{Entry.header}\nDisconnected: **yellow**{e.Reason}\n\n**white**Press enter to return to the main menu...");
            Console.ReadLine();
            Sound.Beep((600, 0.1), (800, 0.1));
            sessionEnded.TrySetResult();
        }

        private async void messageReady(object? sender, string e)
        {
            Packet message = Packet.Deserialize(e);

            switch (message.Type)
            {
                case PacketType.ConnectionReceived:
                    if (message.Body.Count == 0)
                    {
                        Close(CloseStatusCode.InvalidData, "Received malformed hello packet");
                        break;
                    }
                    ID = message.Body[0];
                    Console.WriteLine("\nReceived a response from the server!");
                    break;
                case PacketType.Password:
                    if (Password != null)
                        send(Packet.New(PacketType.Password, Password));
                    else
                    {
                        Sound.Beep((300, 0.1), (0, 0.05), (300, 0.1));
                        await menu.Navigate(0);
                    }
                    break;
                case PacketType.Name:
                    if (message.Body.Count == 0)
                        send(Packet.New(PacketType.Name, Name));
                    else
                    {
                        Name = message.Body[0];
                        Configuration.Save();
                    }

                    break;
                case PacketType.Level:
                    if (message.Body.Count != 2)
                    {
                        Close(CloseStatusCode.InvalidData, "Received malformed level packet");
                        break;
                    }
                    Level = Maze.Deserialize(message.Body[0]);
                    break;
                case PacketType.Forbidden:
                    if (message.Body.Count != 1)
                    {
                        Mon.Push("**red**Received malformed forbidden packet**gray**");
                        break;
                    }
                    Mon.Push($"Received message from server: **red**{message.Body[0]}**gray**");
                    break;
                case PacketType.Start:
                    RemotePlayersOnTile.Clear();
                    if (PauseMenuOpen)
                        break;
                    Sound.Beep((700, 0.1), (800, 0.1), (1000, 0.07));
                    Draw();
                    inputLoop ??= Task.Run(() => { InputLoop(cts.Token); });
                    break;
                case PacketType.PlayerPosition:

                    if (message.Body.Count != 4)
                    {
                        Mon.Push("**red**Received malformed position packet**gray**");
                        break;
                    }

                    string[] newPos = message.Body[0].Split(',');
                    string[] oldPos = message.Body[1].Split(',');

                    if (newPos.Length != 2
                        || oldPos.Length != 2
                        || !int.TryParse(newPos[0], out int newX) 
                        || !int.TryParse(newPos[1], out int newY)
                        || !int.TryParse(oldPos[0], out int oldX)
                        || !int.TryParse(oldPos[1], out int oldY))
                    {
                        Mon.Push("**red**Received malformed position packet**gray**");
                        break;
                    }

                    Point position = new(newX, newY);
                    Point oldPosition = new(oldX, oldY);

                    if (!RemotePlayersOnTile.ContainsKey(position))
                        RemotePlayersOnTile[position] = [];
                    if (!RemotePlayersOnTile.ContainsKey(oldPosition))
                        RemotePlayersOnTile[oldPosition] = [];

                    if (PauseMenuOpen)
                        break;

                    var char_ = Tile.getChar(Level[oldPosition.X, oldPosition.Y]);

                    if (message.Body[2] == ID)
                    {
                        if (Level[position.X, position.Y] == Tile.TileType.Exit)
                        {
                            send(Packet.New(PacketType.NextLevel));
                            break;
                        }

                        Position = position;

                        if (position == oldPosition)
                            Sound.Beep((200, 0.05)); // Can't move
                        else if (Level[position.X, position.Y] == Tile.TileType.Path) 
                            Sound.Beep((500, 0.05)); // On empty tile

                        Console.SetCursorPosition(oldPosition.X * 2, oldPosition.Y + 1);

                        if (RemotePlayersOnTile[oldPosition].Count > 0) // If one or more remote players are on the tile, redraw one
                            Console.Write(RemotePlayersOnTile[oldPosition][0].Mover);
                        else Console.Write(new string(char_.Item1, char_.Item2));

                        Console.SetCursorPosition(position.X * 2, position.Y + 1);
                        Console.Write(Tile.getChar(Tile.TileType.Player).Item1);

                        Console.ForegroundColor = ConsoleColor.White;
                        break;
                    }

                    if (oldPosition != position)
                    {
                        RemotePlayersOnTile[position].Add((message.Body[2], message.Body[3][0]));
                        RemotePlayersOnTile[oldPosition].Remove((message.Body[2], message.Body[3][0]));
                    }

                    if (PauseMenuOpen) break;

                    if (oldPosition != Position) // Don't draw over the local player
                    {
                        Console.SetCursorPosition(oldPosition.X * 2, oldPosition.Y + 1);
                        Console.Write(new string(char_.Item1, char_.Item2));
                    }
                    if (position != Position) // Don't draw over the local player
                    {
                        Console.SetCursorPosition(position.X * 2, position.Y + 1);
                        Console.Write(message.Body[3]);
                    }

                    break;
                case PacketType.UpdateTile:

                    if (message.Body.Count != 2)
                    {
                        Mon.Push("**red**Received malformed tile update packet**gray**");
                        break;
                    }

                    string[] pos = message.Body[0].Split(',');

                    if (pos.Length != 2
                        || !int.TryParse(pos[0], out int x)
                        || !int.TryParse(pos[1], out int y)
                        || !int.TryParse(message.Body[1], out int newTile))
                    {
                        Mon.Push("**red**Received malformed tile update packet**gray**");
                        break;
                    }

                    Point tile = new(x, y);
                    Tile.TileType newTile_ = (Tile.TileType)newTile;
                    Level[tile.X, tile.Y] = newTile_;

                    if (!RemotePlayersOnTile.ContainsKey(tile))
                        RemotePlayersOnTile[tile] = [];

                    if (PauseMenuOpen) break;

                    if (newTile_ == Tile.TileType.Enemy || tile != Position && RemotePlayersOnTile[tile].Count <= 0)
                    { // Enemies can draw over local and remote players
                        Console.SetCursorPosition(tile.X * 2, tile.Y + 1);
                        Console.Write(Tile.getChar(Level[tile.X, tile.Y]).Item1);
                    }
                    break;
                case PacketType.Score:
                    if (message.Body.Count == 1 && int.TryParse(message.Body[0], out int newScore))
                    {
                        if (newScore > Score)
                            Sound.Beep((600, 0.05));
                        Score = newScore;
                    }
                    else Mon.Push("**red**Received malformed score packet");


                    break;
                case PacketType.PeerDisconnect:

                    if (message.Body.Count != 2)
                    {
                        Mon.Push("**red**Received malformed disconnect packet**gray**");
                        break;
                    }

                    string[] pos_ = message.Body[0].Split(',');

                    if (pos_.Length != 2
                        || !int.TryParse(pos_[0], out int x_)
                        || !int.TryParse(pos_[1], out int y_))
                    {
                        Mon.Push("**red**Received malformed disconnect packet**gray**");
                        break;
                    }

                    Point tile_ = new(x_, y_);

                    if (!RemotePlayersOnTile.TryGetValue(tile_, out List<(string ID, char Mover)>? items))
                        break;

                    foreach (var item in items)
                    {
                        if (item.ID == message.Body[1])
                        {
                            RemotePlayersOnTile[tile_].Remove(item);
                            break;
                        }
                    }

                    if (PauseMenuOpen) break;

                    Console.SetCursorPosition(tile_.X * 2, tile_.Y + 1); // need to check if other players are on this tile
                    Console.Write(Tile.getChar(Level[tile_.X, tile_.Y]).Item1);

                    break;
                case PacketType.Message:
                    if (message.Body.Count != 1)
                    {
                        Mon.Push("**red**Received malformed message packet**gray**");
                        break;
                    }
                    Mon.Push(message.Body[0]);
                    break;
            }
        }

        private async Task InputLoop(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var key = Console.ReadKey(true).Key;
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
                        await menu.Navigate(-1);
                        PauseMenuOpen = false;
                        break;
                }
            }
        }

        private string PasswordPrompt()
        {
            string? password = null;

            while (string.IsNullOrWhiteSpace(password))
            {
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine(Entry.header + " Enter a password");
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("\n> ");
                Console.ForegroundColor = ConsoleColor.Red;
                password = Console.ReadLine();
            }

            return password;
        }

        internal void Draw()
        {
            Console.Clear();

            for (int y = 0; y < Level.GetLongLength(1); y++)
            {
                for (int x = 0; x < Level.GetLongLength(0); x++)
                {
                    var char_ = Tile.getChar(Level[x, y]);

                    Console.SetCursorPosition(x * 2, y + 1);
                    Console.Write(new string(char_.Item1, char_.Item2));
                }
            }
            send(Packet.New(PacketType.GetPlayers));
        }

        internal void send(Packet packet)
        {
            Send(GetSecurePacket(packet.Serialize()));
        }

    }
}
