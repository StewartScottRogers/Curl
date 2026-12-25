using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins STD-517 (BL-6973, ADR-1675): the handler judges no certificate itself, so an <c>ldaps</c>
/// connection the connector opened goes on to the bind whatever host the server's certificate names,
/// as the official curl 8.24.0 for Windows and curl 8.23.0 do under <c>-k</c>. Without <c>-k</c> the
/// connector's handshake refuses such a certificate and no connection reaches the handler.
/// </summary>
[TestClass]
public sealed class LdapsUnnamedHostCertificateTests
{
    [TestMethod]
    [DataRow(LdapDialect.WinLdap, "ldaps://localhost:21902/dc=test", true)]
    [DataRow(LdapDialect.WinLdap, "ldaps://127.0.0.1:21902/dc=test", true)]
    [DataRow(LdapDialect.WinLdap, "ldaps://foo.localhost:21902/dc=test", true)]
    [DataRow(LdapDialect.WinLdap, "ldaps://localhost:21902/dc=test", false)]
    [DataRow(LdapDialect.OpenLdap, "ldaps://localhost:21902/dc=test", true)]
    public async Task ExecuteAsync_LdapsWhoseCertificateDoesNotNameTheHost_GoesOnToTheBind(LdapDialect dialect, string url, bool withCredentials)
    {
        var connection = new ScriptedConnection();
        byte[] certificate = CertificateNaming("other.example");
        var connector = new RecordingConnector(ConnectResult.Connected(connection, null, peerCertificates: [certificate]));
        var handler = new LdapProtocolHandler(connector, dialect, new FakeLogonTokenSource(0));

        await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = withCredentials ? new NetworkCredential("alice", "secret") : null,
        });

        Assert.IsNotEmpty(connection.Sent);
    }

    private static byte[] CertificateNaming(string dnsName)
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest("CN=" + dnsName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(dnsName);
        request.CertificateExtensions.Add(names.Build());
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
