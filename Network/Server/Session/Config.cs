namespace Yep.Network.Server.Session
{
    internal partial class Session
    {
        private void HandleGetConfig()
        {
            if (!authenticated)
            {
                send(Packet.New(PacketType.Forbidden, "You cannot request the server configuration right now."));
                return;
            }
            send(Packet.New(PacketType.Message, Server.GetConfig(true)));
        }
    }
}