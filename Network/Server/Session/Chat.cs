namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void HandleMessage(List<string> args)
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot send messages right now."));
                return;
            }

            if (args.Count > 0)
            {
                server.mon.Push($"{game.PlayerNames[Token]}: {args[0]}");
                Sessions.Broadcast(Packet.New(PacketType.Message, $"{game.PlayerNames[Token]}: {args[0]}").Serialize());

            }
            else server.mon.Push($"**red**Received malformed message packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");
        }
    }
}