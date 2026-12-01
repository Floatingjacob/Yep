using Yep.Core;
using Yep.Network.Client;
using Yep.Network.Server;

namespace Yep
{
    internal static class Configuration
    {
        private static Menu menu = new();
        private static bool menuSetup = false;
        internal static Task Configure()
        {
            if (!menuSetup) { 
            Menu.Screen main = menu.CreateScreen(0, Entry.header + " Configure Game");
            main.AddOptions(
                (() => $"Change starting seed (Current is {Entry.game.startingSeed})", 0, () => { Change("Change starting seed\n", ref Entry.game.startingSeed); return Task.FromResult(true); }),
                (() => $"Change max level size (Current is {Entry.game.maxLevelSize})", 0, () => { Change("Change max level size\n", ref Entry.game.maxLevelSize); Entry.game.maxLevelSize |= 1; return Task.FromResult(true); }),
                (() => $"Change starting level size (Current is {Entry.game.startingLevelSize})", 0, () => { Change("Change starting level size", ref Entry.game.startingLevelSize); Entry.game.startingLevelSize |= 1; return Task.FromResult(true); }),
                (() => $"Change level size increment (Current is {Entry.game.levelSizeIncrement})", 0, () => { Change("Change level size increment", ref Entry.game.levelSizeIncrement); Entry.game.levelSizeIncrement &= ~1u; return Task.FromResult(true); }),
                (() => $"Generate perfect mazes (Currently {(Entry.game.perfectMaze ? "enabled" : "disabled")})", 0, () => { Entry.game.perfectMaze = !Entry.game.perfectMaze; return Task.FromResult(true); }),
                (() => $"Enemy AI type (Currently set to {Entry.game.AiMode})", 0, () => { Entry.game.AiMode = (Enemy.AiMode)Entry.Wrap((int)Entry.game.AiMode + 1, 0, 2); return Task.FromResult(true); }),
                (() => $"BFS ONLY: Steps to follow player after losing sight (Current is {Entry.game.maxEnemyStepsWithoutSight})", 0, () => { Change("Change steps to follow player after losing sight", ref Entry.game.maxEnemyStepsWithoutSight); return Task.FromResult(true); }),
                (() => $"Enemies (Currently {(Entry.game.enemiesEnabled ? "enabled" : "disabled")})", 0, () => { Entry.game.enemiesEnabled = !Entry.game.enemiesEnabled; return Task.FromResult(true); }),
                (() => "Back", 0, () => { return Task.FromResult(false); }));
            }

            LoadGameConfig();
            menu.Navigate(0).Wait();
            SaveGameConfig();

            return Task.CompletedTask;
        }

        private static void Change(string prompt, ref uint variable)
        {
            bool valid = false;

            while (!valid)
            {
                Console.Clear();

                c.colorPrint($"**cyan**{Entry.header} {prompt}\n**yellow**> **red**", false);

                string s = null!;

                while (s == null) s = Console.ReadLine()!;

                valid = uint.TryParse(s, out variable);
            }

            Console.ResetColor();

        }

        private static string BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Yep");
        private static string PathTo(string file)
        {
            if (!Directory.Exists(BaseDir))
                Directory.CreateDirectory(BaseDir);

            return Path.Combine(BaseDir, file);
        }
        internal static void LoadGameConfig()
        {
            if (!File.Exists(PathTo("game.config")))
            {
                SaveGameConfig();
                return;
            }

            string[] config = File.ReadAllLines(PathTo("game.config"));

            if (config.Length != 7)
            {
                SaveGameConfig();
                return;
            }

            Entry.game.serverPassword = config[0];

            if (uint.TryParse(config[1], out uint startingSeed))
                Entry.game.startingSeed = startingSeed;

            if (uint.TryParse(config[2], out uint startingLevelSize))
                Entry.game.startingLevelSize = startingLevelSize;

            if (uint.TryParse(config[3], out uint levelSizeIncrement))
                Entry.game.levelSizeIncrement = levelSizeIncrement;

            if (int.TryParse(config[4], out int perfectMaze))
                Entry.game.perfectMaze = perfectMaze == 1;

            if (uint.TryParse(config[5], out uint maxEnemyStepsWithoutSight))
                Entry.game.maxEnemyStepsWithoutSight = maxEnemyStepsWithoutSight;

            if (int.TryParse(config[6], out int AiMode))
                Entry.game.AiMode = (Enemy.AiMode)AiMode;
        }

        internal static void SaveGameConfig()
        {
            File.WriteAllLines(PathTo("game.config"), [
                    Entry.game.serverPassword,
                    Entry.game.startingSeed.ToString(),
                    Entry.game.startingLevelSize.ToString(),
                    Entry.game.levelSizeIncrement.ToString(),
                    Entry.game.perfectMaze ? "1" : "0",
                    Entry.game.maxEnemyStepsWithoutSight.ToString(),
                    ((int)Entry.game.AiMode).ToString()]);
        }

        internal static void LoadClientConfig(Client client)
        {
            if (!File.Exists(PathTo("client.config")))
            {
                SaveClientConfig(client);
                return;
            }

            string[] config = File.ReadAllLines(PathTo("client.config"));

            if (config.Length != 1)
            {
                SaveClientConfig(client);
                return;
            }

            client.Name = config[0];
        }

        internal static void SaveClientConfig(Client client)
        {
            File.WriteAllLines(PathTo("client.config"), [client.Name]);
        }

    }
}
