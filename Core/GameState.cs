using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Drawing;
using Yep.Network.Server.Session;

namespace Yep.Core
{
    internal class GameState
    {

        internal uint startingSeed = 0;
        internal uint maxLevelSize = 59;
        internal uint startingLevelSize = 5;
        internal uint levelSizeIncrement = 2;
        internal uint maxEnemyStepsWithoutSight = 15;
        internal uint playerRange = 5;
        internal int enemyLevelPenalty = 1;
        internal int enemyPointPentalty = 10;
        internal bool perfectMaze = false;
        internal bool enemiesEnabled = true;
        internal Enemy.AiMode AiMode = Enemy.AiMode.BFS;
        internal string serverPassword = "";

        internal ImmutableDictionary<int, Maze> mazes = ImmutableDictionary<int, Maze>.Empty;
        internal ImmutableDictionary<int, Lock> mazeLocks = ImmutableDictionary<int, Lock>.Empty;
        internal ImmutableDictionary<string, string> PlayerNames = ImmutableDictionary<string, string>.Empty;
        internal ImmutableDictionary<string, int> PlayerScores = ImmutableDictionary<string, int>.Empty;
        internal ImmutableDictionary<string, (int Seed, Point Position, Point OldPosition, char Mover)> PlayerInfo = ImmutableDictionary<string, (int Seed, Point Position, Point OldPosition, char Mover)>.Empty;
        internal ImmutableList<Session> Clients = [];
        internal ConcurrentDictionary<string, string> Association = []; // Token, session ID
        internal ConcurrentDictionary<string, CancellationTokenSource> Zombies = [];

        private readonly Lock MazeLocksLock = new();
        private readonly Lock PlayerScoresLock = new();
        private readonly Lock MazeLock = new();
        private readonly Lock PlayerNamesLock = new();
        private readonly Lock PlayerInfoLock = new();
        private readonly Lock ClientListLock = new();


        internal Maze NewLevel(int seed, uint size)
        {
            lock (MazeLock)
            {
                if (mazes.TryGetValue(seed, out Maze? maze))
                    return maze;

                Maze level = new Maze
                {
                    Seed = seed,
                    Size = Math.Min(maxLevelSize, size),
                    Perfect = perfectMaze,
                    EnemiesEnabled = enemiesEnabled
                };

                level.Generate(AiMode, level.Size);

                mazes = mazes.SetItem(seed, level);

                return level;
            }
        }

        internal void ClearMazes()
        {
            lock (MazeLock)
                mazes = mazes.Clear();
        }

        internal void ModifyPlayerNames(string key, string? value = null, bool remove = false)
        {
            lock (PlayerNamesLock)
            {
                if (remove)
                    PlayerNames = PlayerNames.Remove(key);
                else
                    PlayerNames = PlayerNames.SetItem(key, value ?? key);
            }
        }

        internal void ModifyPlayerScores(string key, int? value = null, bool remove = false)
        {
            lock (PlayerScoresLock)
            {
                if (remove)
                    PlayerScores = PlayerScores.Remove(key);
                else PlayerScores = PlayerScores.SetItem(key, value ?? 0);
            }
        }

        internal void ModifyPlayerInfo(string key, (int Seed, Point Position, Point OldPosition, char Mover)? value = null, bool remove = false)
        {

            if (remove)
            {
                lock (PlayerInfoLock)
                {
                    PlayerInfo = PlayerInfo.Remove(key);
                    return;
                }
            }

            var fallback = NewLevel((int)startingSeed, startingLevelSize).Player_.PlayerBlip;

            lock (PlayerInfoLock)
                PlayerInfo = PlayerInfo.SetItem(key, value ?? ((int)startingSeed, fallback, fallback, key[0]));

        }

        internal void ModifyClientList(Session client, bool remove)
        {
            lock (ClientListLock)
            {
                if (remove)
                    Clients = Clients.Remove(client);
                else Clients = Clients.Add(client);
            }
        }

        internal void UpdateMazeEnemies(int seed, Session session)
        {
            lock (GetMazeLock(seed))
                mazes[seed].UpdateEnemies(session);
        }

        internal void UpdateMazeTile(int seed, int x, int y, Tile.TileType newTile)
        {
            lock (GetMazeLock(seed))
                mazes[seed].Level[x, y] = newTile;
        }

        private Lock GetMazeLock(int seed)
        {
            lock (MazeLocksLock) // xzibit approves
            {
                if (mazeLocks.TryGetValue(seed, out Lock? lock_))
                    return lock_;

                Lock newLock = new();
                mazeLocks = mazeLocks.Add(seed, newLock);
                return newLock;
            }
        }

    }
}
