using WebSocketSharp;
using Yep.Core;

namespace Yep.Network.Client
{
    internal partial class Client
    {
        private string ID = null!;

        private void HandleStart()
        {
            RemotePlayersOnTile.Clear();
            if (PauseMenuOpen)
                return;
            Sound.Beep((700, 0.1), (800, 0.1), (1000, 0.07));
            Draw();
            inputLoop ??= Task.Run(() => { InputLoop(cts.Token); });
        }
        private void HandleConnectionReceived(List<string> args)
        {
            if (args.Count == 0)
            {
                Close(CloseStatusCode.InvalidData, "Received malformed hello packet");
                return;
            }
            ID = args[0];
            Console.WriteLine("\nReceived a response from the server!");
        }

        private void HandleMessage(List<string> args)
        {
            if (args.Count != 1)
            {
                Mon.Push("**red**Received malformed message packet**gray**");
                return;
            }
            Mon.Push(args[0]);
        }
    }
}