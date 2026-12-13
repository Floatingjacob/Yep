namespace Yep.Core.Configuration
{
    internal static class Configuration
    {

        internal static Dictionary<Category, List<ConfigOption>> Options = [];

        internal enum Category
        {
            Enemies,
            Maze,
            Multiplayer
        }

        internal record ConfigOption(
            string Id,
            Func<string> Title,
            Category Category,
            Type Type,
            object DefaultValue,
            Func<bool> ConfigureAction,
            Func<object> Get,
            Action<object> Set,
            bool Sensitive
            );

        private static Menu menu = new();
        private static Menu.Screen main = menu.CreateScreen(0, Entry.header + " Configure Game");
        private static bool menuSetup = false;
        internal static Task Configure()
        {

            Load();
            menu.Navigate(0).Wait();
            Save();

            return Task.CompletedTask;
        }

        private static void ChangeUint(string prompt, ref uint variable)
        {
            bool valid = false;

            while (!valid)
            {
                Console.Clear();

                c.colorPrint($"**cyan**{Entry.header} {prompt}\n**yellow**> **red**", false);

                Console.CursorVisible = true;

                string s = Console.ReadLine()!;

                Console.CursorVisible = false;

                if (string.IsNullOrWhiteSpace(s))
                    break;

                valid = uint.TryParse(s, out variable);
            }

            Console.ResetColor();

        }

        private static void ChangeInt(string prompt, ref int variable)
        {
            bool valid = false;

            while (!valid)
            {
                Console.Clear();

                c.colorPrint($"**cyan**{Entry.header} {prompt}\n**yellow**> **red**", false);

                Console.CursorVisible = true;

                string s = Console.ReadLine()!;

                Console.CursorVisible = false;

                if (string.IsNullOrWhiteSpace(s))
                    break;

                valid = int.TryParse(s, out variable);
            }

            Console.ResetColor();

        }

        private static string BaseDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Yep");
        private static string PathTo(string file)
        {

            if (!Directory.Exists(BaseDir))
                Directory.CreateDirectory(BaseDir);

            return Path.Combine(BaseDir, file);
        }

        internal static void Load()
        {
            if (!menuSetup)
                SetupMenu();

            if (!File.Exists(PathTo("game.config")))
                File.CreateText(PathTo("game.config")).Close();

            Parser.ParseAndLoad(PathTo("game.config"));
            Save(); // In case the config was modified by the parser or smth
        }

        internal static void Save()
        {
            List<string> lines = [];
            foreach (Category category in Options.Keys)
            {
                lines.Add($"[{category}]");
                foreach (ConfigOption option in Options[category])
                    lines.Add($"{option.Id}={option.Get()}");
            }
            File.WriteAllLines(PathTo("game.config"), lines);
        }

        internal static void RegisterOption(ConfigOption option)
        {
            Menu.Screen categoryMenu = null!;

            Options.TryAdd(option.Category, []);
            Options[option.Category].Add(option);

            foreach (var option_ in main.Options)
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(option_.text(), $"Configure {option.Category}"))
                {
                    categoryMenu = menu.Menues[option_.targetMenu];
                    break;
                }
            }

            if (categoryMenu == null)
            {
                categoryMenu = menu.CreateScreen((int)option.Category + 1, $"{Entry.header} Configure {option.Category}");

                foreach (var option_ in main.Options)
                    if (option_.text() == "Back")
                    {
                        main.Options.Remove(option_);
                        break;
                    }

                main.AddOption(() => $"Configure {option.Category}", categoryMenu.Id, () => { return Task.FromResult(true); });

                main.AddOption(() => "Back", 0, () => { return Task.FromResult(false); });

            }

            foreach (var option_ in categoryMenu.Options)
                if (option_.text() == "Back")
                {
                    categoryMenu.Options.Remove(option_);
                    break;
                }

            categoryMenu.AddOption(option.Title, categoryMenu.Id, () => { return Task.FromResult(option.ConfigureAction()); });
            categoryMenu.AddOption(() => "Back", 0, () => { return Task.FromResult(true); });
        }
        internal static void RegisterOptions(params ConfigOption[] options)
        {
            foreach (ConfigOption option in options)
                RegisterOption(option);
        }

        private static void SetupMenu()
        {
            RegisterOptions(
                    new("startingSeed", () => $"Change starting seed (Current is {Entry.game.startingSeed})", Category.Maze, typeof(uint), 0, () => { ChangeUint("Change starting seed\n", ref Entry.game.startingSeed); return true; }, () => { return Entry.game.startingSeed; }, (newVal) => { Entry.game.startingSeed = (uint)newVal; }, false),
                    new("maxLevelSize", () => $"Change max level size (Current is {Entry.game.maxLevelSize})", Category.Maze, typeof(uint), 59, () => { ChangeUint("Change max level size\n", ref Entry.game.maxLevelSize); Entry.game.maxLevelSize |= 1; return true; }, () => { return Entry.game.maxLevelSize; }, (newVal) => { Entry.game.maxLevelSize = (uint)newVal | 1; }, false),
                    new("startingLevelSize", () => $"Change starting level size (Current is {Entry.game.startingLevelSize})", Category.Maze, typeof(uint), 0, () => { ChangeUint("Change starting level size", ref Entry.game.startingLevelSize); Entry.game.startingLevelSize |= 1; return true; }, () => { return Entry.game.startingLevelSize; }, (newVal) => { Entry.game.startingLevelSize = (uint)newVal | 1; }, false),
                    new("levelSizeIncrement", () => $"Change level size increment (Current is {Entry.game.levelSizeIncrement})", Category.Maze, typeof(uint), 0, () => { ChangeUint("Change level size increment", ref Entry.game.levelSizeIncrement); Entry.game.levelSizeIncrement &= ~1u; return true; }, () => { return Entry.game.levelSizeIncrement; }, (newVal) => { Entry.game.levelSizeIncrement = (uint)newVal & ~1u; }, false),
                    new("generatePerfectMazes", () => $"Generate perfect mazes (Currently {(Entry.game.perfectMaze ? "enabled" : "disabled")})", Category.Maze, typeof(bool), false, () => { Entry.game.perfectMaze = !Entry.game.perfectMaze; return true; }, () => { return Entry.game.perfectMaze; }, (newVal) => { Entry.game.perfectMaze = (bool)newVal; }, false),
                    new("deathPenalty", () => $"Player death seed setback (Current is {Entry.game.enemyLevelPenalty})", Category.Enemies, typeof(int), 0, () => { ChangeInt("Change death setback", ref Entry.game.enemyLevelPenalty); return true; }, () => { return Entry.game.enemyLevelPenalty; }, (newVal) => { Entry.game.enemyLevelPenalty = (int)newVal; }, false),
                    new("aiType", () => $"Enemy AI type (Currently set to {Entry.game.AiMode})", Category.Enemies, typeof(Enemy.AiMode), Enemy.AiMode.BFS, () => { Entry.game.AiMode = (Enemy.AiMode)Entry.Wrap((int)Entry.game.AiMode + 1, 0, 2); return true; }, () => { return Entry.game.AiMode; }, (newVal) => { Entry.game.AiMode = (Enemy.AiMode)newVal; }, false),
                    new("maxEnemyStepsWithoutSight", () => $"BFS ONLY: Steps to follow player after losing sight (Current is {Entry.game.maxEnemyStepsWithoutSight})", Category.Enemies, typeof(uint), 0, () => { ChangeUint("Change steps to follow player after losing sight", ref Entry.game.maxEnemyStepsWithoutSight); return true; }, () => { return Entry.game.maxEnemyStepsWithoutSight; }, (newVal) => { Entry.game.maxEnemyStepsWithoutSight = (uint)newVal; }, false),
                    new("enemiesEnabled", () => $"Enemies (Currently {(Entry.game.enemiesEnabled ? "enabled" : "disabled")})", Category.Enemies, typeof(bool), false, () => { Entry.game.enemiesEnabled = !Entry.game.enemiesEnabled; return true; }, () => { return Entry.game.enemiesEnabled; }, (newVal) => { Entry.game.enemiesEnabled = (bool)newVal; }, false),
                    new("serverPassword", () => $"Server password (Currently \"{Entry.game.serverPassword}\")", Category.Multiplayer, typeof(string), string.Empty, () => { Entry.server.SetPassword(); return true; }, () => { return Entry.game.serverPassword; }, (newVal) => { Entry.game.serverPassword = (string)newVal; }, true),
                    new("serverPort", () => $"Server port (Currently {Entry.server.port})", Category.Multiplayer, typeof(int), 9450, () => { ChangeInt("Chose a new server port", ref Entry.server.port); Entry.server.port = Entry.Wrap(Entry.server.port, 1024, 65535); return true; }, () => { return Entry.server.port; }, (newVal) => { Entry.server.port = (int)newVal; }, true),
                    new("name", () => $"Player name (Currently \"{Entry.client.Name}\")", Category.Multiplayer, typeof(string), string.Empty, () => { Entry.ChangeName(); return true; }, () => { return Entry.client.Name; }, (newVal) => { Entry.client.Name = (string)newVal; }, true),
                    new("pointPentalty", () => $"Point penalty for getting caught by an enemy (Currently {Entry.game.enemyPointPentalty} point{((Entry.game.enemyPointPentalty != 1 && Entry.game.enemyPointPentalty != -1) ? "s" : "")})", Category.Enemies, typeof(int), 10, () => { ChangeInt("Change point penalty", ref Entry.game.enemyPointPentalty); return true; }, () => { return Entry.game.enemyPointPentalty; }, (newValue) => { Entry.game.enemyPointPentalty = (int)newValue; }, false));

            menuSetup = true;
        }

    }
}
