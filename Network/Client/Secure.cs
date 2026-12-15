using System.Security.Cryptography;
using System.Text;
using WebSocketSharp;

namespace Yep.Network.Client
{
    public class Secure : WebSocket
    {
        public event EventHandler<string>? MessageReady;
        public event EventHandler? OnSecure;
        private ECDiffieHellman ecd = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        private AesGcm encryptor = null!;
        private AesGcm decryptor = null!;
        internal Monitor Mon = null!;
        private ECDiffieHellman peerEcd = ECDiffieHellman.Create();
        private byte[] publicSpki => ecd.PublicKey.ExportSubjectPublicKeyInfo();
        private bool Secured = false;

        public Secure(string url, params string[] protocols) : base(url, protocols) => OnMessage += onMessage;
        

        public void onMessage(object? sender, MessageEventArgs e)
        {
            File.AppendAllText("log.txt", $"{e.Data}\n");
            string[] message = e.Data.Split('|');

            if (!Secured && message.Length == 2 && message[0] == "PUBKEY")
            {
                peerEcd.ImportSubjectPublicKeyInfo(Convert.FromBase64String(message[1]), out _);

                byte[] shared = ecd.DeriveRawSecretAgreement(peerEcd.PublicKey);
                byte[] keySend = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, null, Encoding.UTF8.GetBytes("ClientToServer"));
                byte[] keyReceive = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, null, Encoding.UTF8.GetBytes("ServerToClient"));

                encryptor = new AesGcm(keySend, 16);
                decryptor = new AesGcm(keyReceive, 16);
                Secured = true;
                OnSecure.Emit(this, new EventArgs());

                Send($"PUBKEY|{Convert.ToBase64String(publicSpki)}");
                return;
            }

            if (!Secured)
                return;

            if (message.Length == 4 && message[0] == "SECURE")
            {
                byte[] cyphertext = Convert.FromBase64String(message[3]);
                byte[] plaintext = new byte[cyphertext.Length];

                try
                {
                    decryptor.Decrypt(Convert.FromBase64String(message[1]), cyphertext, Convert.FromBase64String(message[2]), plaintext);
                    MessageReady?.Invoke(sender, Encoding.UTF8.GetString(plaintext));

                }
                catch (Exception ex)
                {
                    switch (ex)
                    {
                        case CryptographicException:
                            Close(CloseStatusCode.InvalidData, "Packet was modified after being sent");
                            break;
                        case FormatException:
                            Close(CloseStatusCode.InvalidData, "Decoded invalid data");
                            break;
                    }
                }
            }
        }

        public string? GetSecurePacket(string message)
        {
            if (!Secured)
                return null;

            byte[] plaintext = Encoding.UTF8.GetBytes(message);
            byte[] cyphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];
            byte[] nonce = RandomNumberGenerator.GetBytes(12);

            encryptor.Encrypt(nonce, plaintext, cyphertext, tag);

            return $"SECURE|{Convert.ToBase64String(nonce)}|{Convert.ToBase64String(tag)}|{Convert.ToBase64String(cyphertext)}";
        }

    }
}
