using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using TechDebt.Core.Models;

public static class CertificateProbe
{
    public static async Task<DebtScan> ProbeAsync(string host, CancellationToken cancellationToken)
    {
        var findings = new List<DebtFinding>();
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, 443, cancellationToken).ConfigureAwait(false);
            using var ssl = new SslStream(client.GetStream(), false, static (_, _, _, _) => true);
            await ssl.AuthenticateAsClientAsync(host).ConfigureAwait(false);
            if (ssl.RemoteCertificate is null)
            {
                throw new InvalidOperationException("No certificate.");
            }

            var days = (DateTime.Parse(ssl.RemoteCertificate.GetExpirationDateString(), null,
                            System.Globalization.DateTimeStyles.AssumeUniversal).ToUniversalTime()
                        - DateTime.UtcNow).TotalDays;
            if (days <= 20)
            {
                findings.Add(new DebtFinding("CERT_EXPIRY", DebtCategory.Certificate, DebtSeverity.Critical,
                    "Certificate expires soon",
                    $"{host} certificate expires in {(int)days} days.",
                    host, "Renew the TLS certificate before expiry."));
            }
            else
            {
                findings.Add(new DebtFinding("CERT_OK", DebtCategory.Certificate, DebtSeverity.Info,
                    "Certificate valid", $"{host} expires in {(int)days} days.", host, null));
            }
        }
        catch (Exception ex) when (ex is SocketException or AuthenticationException or InvalidOperationException or IOException)
        {
            findings.Add(new DebtFinding("CERT_UNREACHABLE", DebtCategory.Certificate, DebtSeverity.High,
                "Could not inspect certificate", ex.Message, host, "Confirm DNS and 443 access."));
        }

        var score = findings.Any(item => item.Severity == DebtSeverity.Critical) ? 40 : 90;
        return new DebtScan(Guid.NewGuid(), host, DateTimeOffset.UtcNow, score, findings, findings[0].Details);
    }
}
