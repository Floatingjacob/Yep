using WebSocketSharp;
using Yep.Core.Configuration;

namespace Yep.Network.Client
{
    internal partial class Client
    {
        private string? Password;

        private void HandleToken(List<string> args)
        {
            if (args.Count == 0)
                send(Packet.New(PacketType.Token, Token() ?? " "));
            else if (args.Count == 1)
                Token(args[0]);
            else Close(CloseStatusCode.InvalidData, "Received malformed token packet");
        }

        private async void HandlePassword()
        {
            if (Password != null)
                send(Packet.New(PacketType.Password, Password));
            else
            {
                Core.Sound.Beep((300, 0.1), (0, 0.05), (300, 0.1));
                await menu.Navigate(0);
            }
        }

        private void HandleForbidden(List<string> args)
        {
            if (args.Count != 1)
            {
                Mon.Push("**red**Received malformed forbidden packet**gray**");
                return;
            }
            Mon.Push($"Received message from server: **red**{args[0]}**gray**");
        }

        static string? Token(string? token = null)
        {
            string tokenPath = Configuration.PathTo("last.token");

            if (token != null)
            {
                File.WriteAllText(tokenPath, token);
                return token;
            }

            return File.Exists(tokenPath) ? File.ReadAllText(tokenPath) : null;
        }

        private static string PasswordPrompt()
        {
            string? password = null;

            while (string.IsNullOrWhiteSpace(password))
            {
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine(Entry.header + " Enter a password");
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("\n> ");
                Console.ForegroundColor = ConsoleColor.Red;
                password = Console.ReadLine();
            }

            return password;
        }
    }
}