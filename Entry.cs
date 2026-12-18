using Yep.Core;
using Yep.Core.Configuration;
using Yep.Network.Client;
using Yep.Network.Server;

class Entry
{
    internal static string version = "0.9a";
    public static string header = @$"
 /$$     /$$                 
|  $$   /$$/                 
 \  $$ /$$//$$$$$$   /$$$$$$ 
  \  $$$$//$$__  $$ /$$__  $$
   \  $$/| $$$$$$$$| $$  \ $$
    | $$ | $$_____/| $$  | $$
    | $$ |  $$$$$$$| $$$$$$$/
    |__/  \_______/| $$____/ 
                   | $$      
                   | $$      
                   |__/ {version}

";
    internal static GameState game = new();
    internal static Server server = new();
    internal static Client client = new("wss://127.0.0.1:9450");
    private static Menu menu = new();
    private static Maze maze = new();

    static async Task Main(string[] args)
    {
        Sound.Beep((0, 0.1)); // Ensure the sound lib loads at program start so there isn't a pause when the first sound is played
        Configuration.Load();
        Console.Title = "Your Enigmatic Program - A game with mazes";
        Console.CursorVisible = false;
        Menu.Screen main = menu.CreateScreen(0, header + " Your Enigmatic Program\n   A game with mazes");
        main.AddOptions(
            (() => "Singleplayer", 1, null),
            (() => "Multiplayer", 2, null),
            (() => "Game settings", 0, () => { Configuration.Configure().Wait(); return Task.FromResult(true); }),
            (() => "Exit", -1, async () => { Environment.Exit(0); return false; }));

        Menu.Screen singleplayer = menu.CreateScreen(1, header + " Singleplayer");
        singleplayer.AddOptions(
            (() => "Start", 0, async () => { server.Host(false).Wait(); return true; }),
            (() => "Back", 0, null));

        Menu.Screen multiplayer = menu.CreateScreen(2, header + " Multiplayer");
        multiplayer.AddOptions(
            (() => "Host", 3, null),
            (() => "Join", 4, null),
            (() => "Back", 0, null));

        Menu.Screen multiplayerHost = menu.CreateScreen(3, header + " Host Multiplayer");
        multiplayerHost.AddOptions(
            (() => "Start hosting", 0, () => { server.Host(true).Wait(); return Task.FromResult(true); }),
            (() => $"Set password (Currently set to \"{Entry.game.serverPassword}\")", 3, () => { server.SetPassword(); return Task.FromResult(true); }),
            (() => "Back", 2, null));

        Menu.Screen multiplayerJoin = menu.CreateScreen(4, header + " Join Multiplayer");
        multiplayerJoin.AddOptions(
            (() => $"Change name (Currently set to \"{client.Name}\")", 4, () => { ChangeName(); return Task.FromResult(true); }),
            (() => "Connect to a server", 4, async () => { await IpAndConnect(); return true; }),
            (() => "Back", 2, null));

        Menu.Screen paused = menu.CreateScreen(-1, header + " Paused");
        paused.AddOptions(
            (() => "Resume", 0, () => { maze.Draw(); return Task.FromResult(false); }),
            (() => "Exit to main menu", 0, () => { return Task.FromResult(false); }));

        if (args.Length > 0)
        {
            if (args.Length != 3)
            {
                c.colorPrintln("**red**Invalid or malformed arguments.\nProper format is \"Yep <server ip> \"server password\" \"name\"\"");
                Console.ReadKey();
                Environment.Exit(1);
            }
            else await IpAndConnect(args[0], args[1], args[2]);
        }
        await menu.Navigate(0);
    }

    private static async Task IpAndConnect(string? ip = null, string? password = null, string? Name = null)
    {
        string name = client.Name;

        if (ip != null)
        {
            client = new($"wss://{(ip.Contains(':') ? ip : $"{ip}:9450")}") { Name = Name ?? name };
            await client.Initialize(password);
        }
        else
        {
            Console.Clear();
            c.colorPrint($"**cyan**{header} Enter the IP address of the server (empty to cancel)\n\n**yellow**> **red**", false);

            Console.CursorVisible = true;

            ip = Console.ReadLine();

            Console.CursorVisible = false;
            if (string.IsNullOrWhiteSpace(ip))
                return;

            Console.ResetColor();

            client = new($"wss://{(ip.Contains(':') ? ip : $"{ip}:9450")}") { Name = name };
            await client.Initialize(password);
        }
    }

    internal static void ChangeName()
    {
        Console.Clear();
        c.colorPrint($"**cyan**{header} Choose a name\n\n**yellow**> **red**", false);
        string name = null!;

        while (!Server.IsValidName(name)) name = Console.ReadLine()!;

        Console.ResetColor();

        client.Name = name;
        Configuration.Save();

    }
    internal static int Wrap(int value, int min, int max)
    {
        return ((value - min) % (max - min + 1) + (max - min + 1))
               % (max - min + 1) + min;
    }
}
