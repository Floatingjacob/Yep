using System.ComponentModel.Design;
using System.Data;
using System.Drawing;
using WebSocketSharp;
using Yep.Core;

namespace Yep.Network.Client
{
    internal class Client : WebSocket
    {
        private Tile.TileType[,] Level = new Tile.TileType[,] { };
        private Point Position = new(0, 0);
        private Dictionary<Point, List<(string ID, char Mover)>> RemotePlayersOnTile = new();
        private string ID = null!;
        private int Score = 0;
        private Menu menu = new();
        private bool connected;
        internal string Name = "Anonymous";
        private string? Password;
        private bool PauseMenuOpen = false;
        private Monitor Mon = null!;
        private Task inputLoop = null!;
        internal Commands commands = null!;
        private TaskCompletionSource sessionEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource cts = null!;

        internal Client(string url, params string[] protocols) : base (url, protocols)
        {
            Configuration.LoadClientConfig(this);
        }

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
                (() => "Attempt password", 0, async () => {Send(Packet.New(PacketType.Password, PasswordPrompt()).Serialize()); return false; }),
                (() => "Run away", 0, async () => { Close(CloseStatusCode.Normal, "Couldn't guess password"); cts.Cancel(); return false; }));

            OnMessage += onMessage;
            OnOpen += onOpen;
            OnClose += onClose;
            
            
            Task.Run(Connect); // I want my beeping dots

            Console.Clear();

            c.colorPrint($"**cyan**{Entry.header} Connecting to server", false);

            while (!connected)
            {
                Sound.Beep((700, 0.05));
                Console.Write('.');
                await Task.Delay(500);
            }

            await sessionEnded.Task;
            
        }


        private async void onClose(object? sender, CloseEventArgs e)
        {
            connected = false;
            //Mon.Visible = false;

            cts.Cancel();

            Console.Clear();

            c.colorPrintln($"**cyan**{Entry.header}\nDisconnected: **yellow**{e.Reason}\n\n**white**Press enter to return to the main menu...");
            Console.ReadLine();
            Sound.Beep((600, 0.1), (800, 0.1));
            sessionEnded.TrySetResult();
        }

        private void onOpen(object? sender, EventArgs e)
        {
            connected = true;
        }

        private async void onMessage(object? sender, MessageEventArgs e)
        {
            Packet message = Packet.Deserialize(e.Data);

            switch (message.Type)
            {
                case PacketType.ConnectionReceived:
                    ID = message.Body[0];
                    Console.WriteLine("\nReceived a response from the server!");
                    break;
                case PacketType.Password:
                    if (Password != null)
                        Send(Packet.New(PacketType.Password, Password).Serialize());
                    else
                    {
                        Sound.Beep((300, 0.1), (0, 0.05), (300, 0.1));
                        await menu.Navigate(0);
                    }
                    break;
                case PacketType.Name:
                    if (message.Body.Count == 0)
                        Send(Packet.New(PacketType.Name, Name).Serialize());
                    else
                    {
                        Name = message.Body[0];
                        Configuration.SaveClientConfig(this);
                    }

                    break;
                case PacketType.Level:
                    Level = Maze.Deserialize(message.Body[0]);
                    break;
                case PacketType.Forbidden:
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
                    Point position = new(int.Parse(message.Body[0].Split(',')[0]), int.Parse(message.Body[0].Split(',')[1]));
                    Point oldPosition = new(int.Parse(message.Body[1].Split(',')[0]), int.Parse(message.Body[1].Split(',')[1]));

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
                            Send(Packet.New(PacketType.NextLevel).Serialize());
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
                    Point tile = new(int.Parse(message.Body[0].Split(',')[0]), int.Parse(message.Body[0].Split(',')[1]));
                    Tile.TileType newTile = (Tile.TileType)int.Parse(message.Body[1]);
                    Level[tile.X, tile.Y] = newTile;

                    if (!RemotePlayersOnTile.ContainsKey(tile))
                        RemotePlayersOnTile[tile] = [];

                    if (PauseMenuOpen) break;

                    if (newTile == Tile.TileType.Enemy || tile != Position && RemotePlayersOnTile[tile].Count <= 0)
                    { // Enemies can draw over local and remote players
                        Console.SetCursorPosition(tile.X * 2, tile.Y + 1);
                        Console.Write(Tile.getChar(Level[tile.X, tile.Y]).Item1);
                    }
                    break;
                case PacketType.Score:
                    Sound.Beep((600, 0.05));
                    if (int.TryParse(message.Body[0], out int newScore))
                        Score = newScore;
                    else Score++;

                    break;
                case PacketType.PeerDisconnect:
                    
                    Point tile_ = new(int.Parse(message.Body[0].Split(',')[0]), int.Parse(message.Body[0].Split(',')[1]));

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
                    // should send different IDs for different message types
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
                        Send(Packet.New(PacketType.Move, ((int)Player.Direction.Left).ToString()).Serialize());
                        break;
                    case ConsoleKey.RightArrow:
                        Send(Packet.New(PacketType.Move, ((int)Player.Direction.Right).ToString()).Serialize());
                        break;
                    case ConsoleKey.UpArrow:
                        Send(Packet.New(PacketType.Move, ((int)Player.Direction.Up).ToString()).Serialize());
                        break;
                    case ConsoleKey.DownArrow:
                        Send(Packet.New(PacketType.Move, ((int)Player.Direction.Down).ToString()).Serialize());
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
            Send(Packet.New(PacketType.GetPlayers).Serialize());
        }
    }
}
