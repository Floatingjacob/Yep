using Yep.Network.Client;
using Yep.Network.Server;

namespace Yep
{
    internal static class Configuration
    {
        private static string BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Yep");
        private static string PathTo(string file)
        {
            if (!Directory.Exists(BaseDir))
                Directory.CreateDirectory(BaseDir);

            return Path.Combine(BaseDir, file);
        }
        internal static void LoadServerConfig(Server server)
        {
            if (!File.Exists(PathTo("server.config")))
            {
                SaveServerConfig(server);
                return;
            }

            string[] config = File.ReadAllLines(PathTo("server.config"));

            if (config.Length != 5)
            {
                SaveServerConfig(server);
                return;
            }

            server.password = config[0];

            if (uint.TryParse(config[1], out uint startingSeed))
                server.game.startingSeed = startingSeed;

            if (uint.TryParse(config[2], out uint startingLevelSize))
                server.game.startingLevelSize = startingLevelSize;

            if (uint.TryParse(config[3], out uint levelSizeIncrement))
                server.game.levelSizeIncrement = levelSizeIncrement;

            if (int.TryParse(config[4], out int perfectMaze))
                server.game.perfectMaze = perfectMaze == 1;
        }

        internal static void SaveServerConfig(Server server)
        {
            File.WriteAllLines(PathTo("server.config"), [
                    server.password,
                    server.game.startingSeed.ToString(),
                    server.game.startingLevelSize.ToString(),
                    server.game.levelSizeIncrement.ToString(),
                    server.game.perfectMaze ? "1" : "0"]);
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
