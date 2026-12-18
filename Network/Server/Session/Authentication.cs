namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void HandlePassword(List<string> args)
        {
            if (args.Count > 0)
            {
                if (args[0] == Entry.game.serverPassword)
                    Initialize();
                else send(Packet.New(PacketType.Password));
            }
            else
                server.mon.Push($"**red**Received malformed password packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");

        }

        private void HandleToken(List<string> args)
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot perform token operations right now"));
                return;
            }

            Token ??= new Random().GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-)(*&^%$#@!~:/?.>,<", 16);

            if (args.Count == 1)
#pragma warning disable CS0642
                if (string.IsNullOrWhiteSpace(args[0])) ; // Intentional
#pragma warning restore CS0642
                else if (game.Association.TryGetValue(args[0], out string? sessionId) && !Sessions.ActiveIDs.Contains(sessionId))
                    Token = args[0];
                else server.mon.Push($"Received invalid token from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");
            else server.mon.Push($"Received invalid token packet from \"{(game.PlayerNames.TryGetValue(Token, out string? name) ? name : ID)}\"");

            send(Packet.New(PacketType.Token, Token));
            game.Association[Token] = ID;
            TokenReceived.TrySetResult();
        }

    }
}