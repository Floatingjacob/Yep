using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using WebSocketSharp.Server;
using Yep.Core;
using Yep.Core.Configuration;

namespace Yep.Network.Server
{
    internal class Server
    {
        internal WebSocketServer wssv = null!;
        internal Monitor mon = null!;
        internal Commands commands = null!;
        internal CancellationTokenSource cts = null!;
        internal bool Multiplayer = true;
        internal int port = 9450;

        internal async Task Host(bool multiplayer)
        {
            Configuration.Load();
            IPAddress address;
            Multiplayer = multiplayer;

            cts = new();
            mon = new(cts.Token, this);

            commands = new(this, Entry.game);
            commands.RegisterAll();

            if (multiplayer)
                address = IPAddress.Parse("0.0.0.0");
            else
            {
                port = GetPort();
                address = IPAddress.Parse("127.0.0.1");
            }

            wssv = new(address, port, true);

            wssv.SslConfiguration.ServerCertificate = GetCertificate();

            wssv.AddWebSocketService("/", () => new Session.Session(Entry.game, this));

            Entry.game.ClearMazes();

            Entry.game.NewLevel((int)Entry.game.startingSeed, Entry.game.startingLevelSize);

            wssv.Log.Level = WebSocketSharp.LogLevel.Error;
            wssv.Log.Output = (logData, filePath) => mon.Push($"**dgray**[Websocket {logData.Level}] {logData.Message}**white**");
            
            wssv.Start();

            Console.Clear();
            if (multiplayer)
                mon.Push($"**green**Server started on port {port}! Password is **dgreen**\"{Entry.game.serverPassword}\"\n**yellow**Type \"join\" to start playing.**white**");
            else
            {
                mon.Push($"**green**Server started!\n**yellow**Type \"join\" to start playing, if a new window hasn't already appeared.**white**");
                commands.TryRun("join");
            }
            await mon.Open();
        }

        internal void SetPassword()
        {
            Console.Clear();

            c.colorPrint($"**cyan**{Entry.header} Choose a password (empty for none)\n**yellow**> **red**", false);

            Entry.game.serverPassword = Console.ReadLine() ?? "";

            Console.Clear();
        }

        static internal bool IsValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            if (name.Length <= 0) return false;
            if (name.Length >= 20) return false;
            return true;
        }

        internal string PlayerInfos()
        {
            string result = "";
            foreach (var kv in Entry.game.PlayerNames.OrderBy(k => k.Value))
            {
                var playerInfo = Entry.game.PlayerInfo[kv.Key];
                result += $"\n**yellow**{kv.Value}\n  **gray**Score: **yellow**{Entry.game.PlayerScores[kv.Key]}\n  **gray**Seed: **yellow**{playerInfo.Seed}**white**\n  **gray**Mover: **yellow**\"{playerInfo.Mover}\"";
            }
            return result;
        }

        internal int GetPort()
        {
            TcpListener listener = new(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        internal static string GetConfig(bool hideSensitive)
        {
            string result = "\n";

            foreach (Configuration.Category key in Configuration.Options.Keys)
            {
                result += $"**yellow**[{key}]**white**\n";

                foreach (Configuration.ConfigOption option in Configuration.Options[key])
                {
                    if (hideSensitive && option.Sensitive) // Don't send passwords and shiz
                        continue;
                    result += $"**gray**{option.Id}=**yellow**{option.Get()}**white**\n";
                }
            }
            return result;
        }

        internal X509Certificate2 GetCertificate()
        {
            if (!File.Exists(Configuration.PathTo("certificate.pfx")) || !File.Exists(Configuration.PathTo("certificate.password")))
                return GenerateCertificate();

            X509Certificate2 cert = X509CertificateLoader.LoadPkcs12FromFile(Configuration.PathTo("certificate.pfx"), File.ReadAllText(Configuration.PathTo("certificate.password")), X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.Exportable);

            if (cert.NotAfter <= DateTime.Now)
            {
                X509Certificate2 renewed = GenerateCertificate(cert);
                cert.Dispose();
                return renewed;
            }

            return cert;
        }

        private X509Certificate2 GenerateCertificate(X509Certificate2? oldCertificate = null)
        {
            CertificateRequest request = new(new X500DistinguishedName("CN=Yep"), oldCertificate?.GetRSAPrivateKey() ?? RSA.Create(2048), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, pathLengthConstraint: 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], true));
            
            X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddYears(1));

            string password = new Random().GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-)(*&^%$#@!~`\\|]}[{';:/?.>,<", 64);
            byte[] pfxBytes = certificate.Export(X509ContentType.Pfx, password);
            File.WriteAllText(Configuration.PathTo("certificate.password"), password);
            File.WriteAllBytes(Configuration.PathTo("certificate.pfx"), pfxBytes);

            return X509CertificateLoader.LoadPkcs12FromFile(Configuration.PathTo("certificate.pfx"), File.ReadAllText(Configuration.PathTo("certificate.password")), X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.UserKeySet);;
        }

    }
}
