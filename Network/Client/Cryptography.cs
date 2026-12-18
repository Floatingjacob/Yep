using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Yep.Core.Configuration;

namespace Yep.Network.Client
{
    internal partial class Client
    {
        private string receivedThumbprint = null!;
        private string savedThumbprint = null!;

        private bool verifyServerCert(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors)
        {
            if (certificate == null || DateTime.Parse(certificate.GetExpirationDateString()) <= DateTime.Now)
                return false;

            using X509Certificate cert = new(certificate);
            
            return TofuThingy(Url.Host, Convert.ToHexString(SHA256.HashData(cert.GetPublicKey())));
        }

        private bool TofuThingy(string host, string thumbprint)
        {
            string hosts = Configuration.PathTo("known-hosts.txt");

            receivedThumbprint = thumbprint;

            if (!File.Exists(hosts))
                File.CreateText(hosts).Close();

            string[] lines = File.ReadAllLines(hosts);

            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[0] == host)
                {
                    savedThumbprint = parts[1];
                    if (savedThumbprint.Equals(thumbprint, StringComparison.OrdinalIgnoreCase))
                        return true;
                    else
                    {
                        menu.Navigate(2).Wait();
                        if (savedThumbprint == thumbprint)
                        {
                            lines[i] = $"{host} {thumbprint}{Environment.NewLine}";
                            File.WriteAllLines(hosts, lines);
                            return true;
                        }
                        else return false;
                    }
                }
            }

            menu.Navigate(1).Wait();

            if (!sessionEnded.Task.IsCompleted)
                File.AppendAllText(hosts, $"{host} {thumbprint}{Environment.NewLine}");

            return true;
        }
    }
}