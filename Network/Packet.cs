namespace Yep.Network
{
    internal class Packet()
    {
        internal required PacketType Type { get; init; }
        internal List<string> Body { get; init; } = [];

        internal static Packet New(PacketType type)
        {
            return new() { Type = type, Body = [] };
        }

        internal static Packet New(PacketType type, params string[] body)
        {
            return new() { Type = type, Body = [.. body] };
        }

        internal string Serialize()
        {
            string result = $"{(int)Type}";

            if (Body != null)
                Body.ForEach(x => result += $"|{x.Replace("|", "\\|")}");

            return result;
        }

        internal static Packet Deserialize(string serializedPacket)
        {
            PacketType type = (PacketType)1;
            List<string> body = [];

            int p = 0;
            string buffer = "";
            string typeBuffer = "";
            bool findingType = true;

            while (serializedPacket.Length > p)
            {
                switch (serializedPacket[p])
                {
                    case '\\':

                        if (serializedPacket.Length > p + 1 && serializedPacket[p + 1] == '|')
                        {
                            buffer += serializedPacket[p + 1];
                            p++;
                        }
                        else buffer += serializedPacket[p];
                        break;
                    case '|':

                        if (findingType)
                        {
                            findingType = false;

                            if (int.TryParse(typeBuffer, out int typeInt))
                            {
                                type = (PacketType)typeInt;
                                typeBuffer = "";
                            }
                            else
                            {
                                Entry.server.mon?.Push($"**red**ERROR: Failed to parse packet type from \"{typeBuffer}\".**gray**");
                                Entry.client.Mon?.Push($"**red**ERROR: Failed to parse packet type from \"{typeBuffer}\".**gray**");
                                type = PacketType.Unknown;
                                typeBuffer = "";
                            }
                            break;
                        }

                        body.Add(buffer);
                        buffer = "";
                        break;
                    default:
                        if (findingType && char.IsDigit(serializedPacket[p]))
                        {
                            typeBuffer += serializedPacket[p];
                            break;
                        }
                        buffer += serializedPacket[p];
                        break;
                }

                p++;
            }

            if (findingType && !string.IsNullOrWhiteSpace(typeBuffer))
            {
                if (int.TryParse(typeBuffer, out int typeInt))
                    type = (PacketType)typeInt;
                else
                {
                    Entry.server.mon?.Push($"**red**ERROR: Failed to parse packet type from \"{typeBuffer}\".**gray**");
                    Entry.client.Mon?.Push($"**red**ERROR: Failed to parse packet type from \"{typeBuffer}\".**gray**");
                    type = PacketType.Unknown;
                }
            }

            if (buffer.Length > 0)
                body.Add(buffer);

            return new() { Type = type, Body = body };
        }

    }

    internal enum PacketType
    {
        ConnectionReceived,
        Unknown,
        Message,
        Level,
        Start,
        NextLevel,
        Move,
        PlayerPosition,
        UpdateTile,
        Name,
        Score,
        GetPlayers,
        PeerDisconnect,
        Password,
        Forbidden,
        GetConfig,
        Token
    }
}
