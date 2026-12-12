namespace Yep.Network.Client
{
    internal class Commands(Client client, Monitor mon)
    {
        CommandHandler cmh = new(mon);
        public void RegisterAll()
        {
            cmh.RegisterCommand("name", "Shows or changes your display name.", (args) => { Name(args); return Task.CompletedTask; }, optionalArguments: ["new name"]);
            cmh.RegisterCommand("close", "Closes the monitor and returns to the pause menu.", (args) => { return Task.CompletedTask; }); // Dummy command
            cmh.RegisterCommand("clear", "Clears the monitor's output and history.", (args) => { mon.Clear(); return Task.CompletedTask; });
            cmh.RegisterCommand("list", "Displays the name, seed, score, and mover of all connected players.", (args) => { client.Send(Packet.New(PacketType.GetPlayers, "list").Serialize()); return Task.CompletedTask; });
            cmh.RegisterCommand("config", "Displays the server's configuration.", (args) => { client.Send(Packet.New(PacketType.GetConfig).Serialize()); return Task.CompletedTask; });
        }

        public async Task<bool> TryRun(string commandString)
        {
            return await cmh.Dispatch(commandString);
        }

        private void Name(List<string> args)
        {
            if (args.Count == 0)
                mon.Push($"\nYour name is **yellow**\"{client.Name}\"**white**");
            else
            {
                if (!Server.Server.IsValidName(args[0]))
                {
                    mon.Push("\n**red**Your name is invalid**white**");
                    return;
                }
                client.Name = args[0];
                client.Send(Packet.New(PacketType.Name, args[0]).Serialize());
            }
        }
    }
}
