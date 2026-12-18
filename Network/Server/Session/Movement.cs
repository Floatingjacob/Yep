using System.Drawing;
using Yep.Core;

namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void HandleNextLevel()
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot request levels right now"));
                return;
            }
            int nextLevel = game.PlayerInfo[Token].Seed + 1;

            Maze currentLevel = game.mazes[nextLevel - 1];

            if (currentLevel.Level[game.PlayerInfo[Token].Position.X, game.PlayerInfo[Token].Position.Y] != Tile.TileType.Exit)
                return;

            ChangeLevel(nextLevel);

            string message = $"{game.PlayerNames[Token]} advanced to seed {nextLevel}";

            server.mon.Push(message);

            Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());
        }

        private void HandleMove(List<string> args)
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot move right now."));
                return;
            }
            (int Seed, Point Position, Point OldPosition, char Mover) playerInfo = game.PlayerInfo[Token];

            Point direction = new(0, 0);

            if (args.Count <= 0 || !int.TryParse(args[0], out int directionInt))
            {
                server.mon.Push($"**red**Received malformed movement packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");
                return;
            }

            switch ((Player.Direction)directionInt)
            {
                case Player.Direction.Left:
                    direction = new(-1, 0);
                    break;
                case Player.Direction.Right:
                    direction = new(1, 0);
                    break;
                case Player.Direction.Up:
                    direction = new(0, -1);
                    break;
                case Player.Direction.Down:
                    direction = new(0, 1);
                    break;
            }

            Point newPos = new(playerInfo.Position.X + direction.X, playerInfo.Position.Y + direction.Y);

            if (!game.mazes[playerInfo.Seed].HasTile(newPos))
                return;

            Tile.TileType targetTile = game.mazes[playerInfo.Seed].Level[newPos.X, newPos.Y];

            if (targetTile == Tile.TileType.Enemy)
            {   // If the player moves into an enemy, they lose 10 points or get sent back to the previous seed if they don't have enough points

                foreach (Enemy enemy in game.mazes[playerInfo.Seed].Enemies)
                {
                    // Remove enemy regardless of how many points the player has, so it can't spawn camp the player
                    if (enemy.Position == newPos)
                    {
                        game.mazes[playerInfo.Seed].Enemies.Remove(enemy);
                        break;
                    }
                }

                UpdateTile(playerInfo.Seed, newPos, Tile.TileType.Path);

                if (game.PlayerScores[Token] >= game.enemyPointPentalty)
                {
                    game.ModifyPlayerScores(Token, game.PlayerScores[Token] - game.enemyPointPentalty);
                    send(Packet.New(PacketType.Score, game.PlayerScores[Token].ToString()));
                }
                else
                {
                    string message = $"{game.PlayerNames[Token]} was found by an enemy and sent to seed {Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty)}";
                    server.mon.Push(message);
                    Sessions.Broadcast(Packet.New(PacketType.Message, message).Serialize());
                    ChangeLevel(Math.Max(0, playerInfo.Seed - game.enemyLevelPenalty));
                    return;
                }
            }

            if (Player.CanMoveTo(targetTile))
                game.ModifyPlayerInfo(Token, (playerInfo.Seed, newPos, playerInfo.Position, playerInfo.Mover));
            else game.ModifyPlayerInfo(Token, (playerInfo.Seed, playerInfo.Position, playerInfo.Position, playerInfo.Mover));

            SendPlayer();

            switch (game.mazes[playerInfo.Seed].Level[game.PlayerInfo[Token].Position.X, game.PlayerInfo[Token].Position.Y])
            {
                case Tile.TileType.Point:
                    game.ModifyPlayerScores(Token, game.PlayerScores[Token] + 1);
                    UpdateTile(playerInfo.Seed, game.PlayerInfo[Token].Position, Tile.TileType.Path);
                    send(Packet.New(PacketType.Score, game.PlayerScores[Token].ToString()));
                    break;
            }
            game.UpdateMazeEnemies(playerInfo.Seed, this);
        }

        internal void ChangeLevel(int targetSeed, int? x = null, int? y = null)
        {

            Maze newLevel = game.NewLevel(targetSeed, game.startingLevelSize + (uint)Math.Abs(targetSeed - game.startingSeed) * game.levelSizeIncrement);

            send(Packet.New(PacketType.Level, newLevel.Serialize(), string.Join(',', newLevel.Entrance)));
            send(Packet.New(PacketType.Start));

            Point startingPos = newLevel.Entrance;

            long max = newLevel.Size - 1;

            if (max < x || x < 0 || max < y || y < 0)
            {
                x = null;
                y = null;
            }

            game.ModifyPlayerInfo(Token, (targetSeed, new Point(x ?? startingPos.X, y ?? startingPos.Y), new Point(x ?? startingPos.X, y ?? startingPos.Y), game.PlayerNames[Token][0]));

            SendPlayer();
        }
    }
}