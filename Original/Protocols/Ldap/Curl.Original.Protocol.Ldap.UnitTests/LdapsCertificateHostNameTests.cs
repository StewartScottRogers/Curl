using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins STD-472 (BL-6881): over <c>ldaps</c> the WinLDAP build checks that the server's certificate
/// names the host even under <c>-k</c>, so a certificate for another host ends the bind as
/// <c>Server Down</c> (exit 38), measured with curl 8.23.0 against a loopback LDAPS mock whose
/// certificate names only 127.0.0.1 (<c>-k --resolve zz.example:P:127.0.0.1</c> failed, 127.0.0.1 passed,
/// with and without <c>-u</c>).
/// </summary>
[TestClass]
public sealed class LdapsCertificateHostNameTests
{
    private const string ServerDownMessage = "LDAP local: bind via ldap_win_bind Server Down";

    private static byte[] CertificateNaming(string? commonName, string[] dnsNames, string[] ipAddresses)
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest(commonName is null ? "O=none" : "CN=" + commonName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        foreach (string dnsName in dnsNames)
        {
            names.AddDnsName(dnsName);
        }

        foreach (string ipAddress in ipAddresses)
        {
            names.AddIpAddress(IPAddress.Parse(ipAddress));
        }

        if (dnsNames.Length + ipAddresses.Length > 0)
        {
            request.CertificateExtensions.Add(names.Build());
        }

        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }

    private static IReadOnlyList<ReadOnlyMemory<byte>> Chain(byte[] certificate) => [certificate];

    [TestMethod]
    public void Names_NoCertificateWasSent_AcceptsTheHost()
    {
        Assert.IsTrue(LdapsCertificateHostName.Names([], "zz.example"));
    }

    [TestMethod]
    public void Names_TheCertificateCannotBeRead_NamesNothing()
    {
        Assert.IsFalse(LdapsCertificateHostName.Names(Chain([1, 2, 3]), "zz.example"));
    }

    [TestMethod]
    public void Names_AnIpAddressTheCertificateListsInItsSubjectAlternativeNames_IsNamed()
    {
        var chain = Chain(CertificateNaming("127.0.0.1", [], ["127.0.0.1", "::1"]));

        Assert.IsTrue(LdapsCertificateHostName.Names(chain, "127.0.0.1"));
        Assert.IsTrue(LdapsCertificateHostName.Names(chain, "[::1]"));
        Assert.IsFalse(LdapsCertificateHostName.Names(chain, "127.0.0.2"));
    }

    [TestMethod]
    public void Names_AnIpAddressWhenTheCertificateListsNoIpAddress_IsNotNamedEvenByItsCommonName()
    {
        var chain = Chain(CertificateNaming("127.0.0.1", ["zz.example"], []));

        Assert.IsFalse(LdapsCertificateHostName.Names(chain, "127.0.0.1"));
    }

    [TestMethod]
    [DataRow("zz.example", true)]
    [DataRow("ZZ.Example", true)]
    [DataRow("zz.example.", true)]
    [DataRow("other.example", false)]
    [DataRow("a.zz.example", false)]
    public void Names_AHostNameAgainstADnsSubjectAlternativeName_IsNamedWhenTheyMatchIgnoringCase(string host, bool expected)
    {
        var chain = Chain(CertificateNaming("ignored.example", ["zz.example"], []));

        Assert.AreEqual(expected, LdapsCertificateHostName.Names(chain, host));
    }

    [TestMethod]
    [DataRow("a.zz.example", true)]
    [DataRow("A.ZZ.example", true)]
    [DataRow("zz.example", false)]
    [DataRow("a.b.zz.example", false)]
    [DataRow("a.other.example", false)]
    [DataRow("localhost", false)]
    public void Names_AHostNameAgainstAWildcardDnsName_IsNamedByOneLeftMostLabel(string host, bool expected)
    {
        var chain = Chain(CertificateNaming(null, ["*.zz.example"], []));

        Assert.AreEqual(expected, LdapsCertificateHostName.Names(chain, host));
    }

    [TestMethod]
    public void Names_AWildcardWithOnlyOneDot_NamesNoHost()
    {
        var chain = Chain(CertificateNaming(null, ["*.example"], []));

        Assert.IsFalse(LdapsCertificateHostName.Names(chain, "zz.example"));
    }

    [TestMethod]
    [DataRow("zz.example", true)]
    [DataRow("other.example", false)]
    public void Names_AHostNameAgainstACertificateWithoutDnsNames_IsNamedByTheCommonName(string host, bool expected)
    {
        var chain = Chain(CertificateNaming("zz.example", [], ["127.0.0.1"]));

        Assert.AreEqual(expected, LdapsCertificateHostName.Names(chain, host));
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWhoseCertificateDoesNotNameTheHost_FailsWithServerDownAndClosesTheConnection()
    {
        var connection = new ScriptedConnection();
        var events = new RecordingTransferEvents();

        TransferResult result = await RunAsync(LdapDialect.WinLdap, connection, CertificateNaming("127.0.0.1", [], ["127.0.0.1"]), events);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, ServerDownMessage), result);
        Assert.IsTrue(connection.IsDisposed);
        Assert.IsEmpty(connection.Sent);
        CollectionAssert.Contains(events.Lines, "LDAP local: trying to establish encrypted connection");
        Assert.AreEqual("shutting down connection #0", events.Lines[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWhoseCertificateDoesNotNameTheHostAndWhoseUrlIsBad_FailsWithTheUrlRefusalFirst()
    {
        var connection = new ScriptedConnection();
        var connector = new RecordingConnector(ConnectResult.Connected(connection, null, peerCertificates: Chain(CertificateNaming("127.0.0.1", [], ["127.0.0.1"]))));
        var handler = new LdapProtocolHandler(connector, LdapDialect.WinLdap, new FakeLogonTokenSource(0));

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ldaps://zz.example:21902/dc=test?uid?bogus"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWhoseCertificateNamesTheHost_GoesOnToTheBind()
    {
        var connection = new ScriptedConnection();

        TransferResult result = await RunAsync(LdapDialect.WinLdap, connection, CertificateNaming(null, ["zz.example"], []), new RecordingTransferEvents());

        Assert.AreNotEqual(ServerDownMessage, result.ErrorMessage);
        Assert.IsNotEmpty(connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapLdapsWhoseCertificateDoesNotNameTheHost_GoesOnToTheBind()
    {
        var connection = new ScriptedConnection();

        TransferResult result = await RunAsync(LdapDialect.OpenLdap, connection, CertificateNaming("127.0.0.1", [], ["127.0.0.1"]), new RecordingTransferEvents());

        Assert.AreNotEqual(ServerDownMessage, result.ErrorMessage);
        Assert.IsNotEmpty(connection.Sent);
    }

    private static async Task<TransferResult> RunAsync(LdapDialect dialect, ScriptedConnection connection, byte[] certificate, RecordingTransferEvents events)
    {
        var connector = new RecordingConnector(ConnectResult.Connected(connection, null, peerCertificates: Chain(certificate)));
        var handler = new LdapProtocolHandler(connector, dialect, new FakeLogonTokenSource(0));

        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ldaps://zz.example:21902/dc=test"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("alice", "secret"),
            Events = events,
        });
    }
}
