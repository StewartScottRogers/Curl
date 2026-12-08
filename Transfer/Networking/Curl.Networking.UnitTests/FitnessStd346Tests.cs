using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-346, measured with WSL curl 8.18.0 (OpenSSL 3.5.5) against <c>openssl s_server</c> with a
/// certificate for <c>localhost</c> and <c>--resolve xn--caf-dma.test:...</c>: the host name
/// mismatch message names the host as the URL spelled it (<c>café.test</c>, <c>CAFÉ.test</c>,
/// <c>LOCAL.test</c>, <c>café.test.</c>, the percent-decoded <c>café.test</c>), and a typed
/// <c>xn--caf-dma.test</c> stays as typed, for the subject-alternative-name message and the
/// common-name one alike.
/// </summary>
[TestClass]
public sealed class FitnessStd346Tests
{
    private const string Punycode = "xn--caf-dma.test";

    private const string NoAlternativeName = "SSL: no alternative certificate subject name matches target hostname '{0}'";

    private const string CommonNameMismatch = "SSL: certificate subject name 'localhost' does not match target hostname '{0}'";

    [TestMethod]
    [DataRow(NoAlternativeName, "café.test")]
    [DataRow(NoAlternativeName, "CAFÉ.test")]
    [DataRow(CommonNameMismatch, "café.test")]
    public void OpenSslMismatchNamingTypedHost_PunycodeVerifiedHost_NamesTheHostAsTyped(string format, string typedHost)
    {
        var message = TlsFailureMessages.OpenSslMismatchNamingTypedHost(string.Format(format, Punycode), Punycode, typedHost);

        Assert.AreEqual(string.Format(format, typedHost), message);
    }

    [TestMethod]
    public void OpenSslMismatchNamingTypedHost_AMessageThatNamesNoHostName_IsKept()
    {
        const string ipAddress = "SSL: no alternative certificate subject name matches target ipv4 address '127.0.0.1'";

        Assert.AreEqual(ipAddress, TlsFailureMessages.OpenSslMismatchNamingTypedHost(ipAddress, "127.0.0.1", "127.0.0.1"));
    }

    [TestMethod]
    public void NamingHostAsTyped_FailedHandshakeToAUnicodeHost_NamesTheTypedHostAndKeepsTheExitCode()
    {
        var target = new ConnectTarget(Punycode, 443, UseTls: true) { TlsDisplayHost = "café.test" };
        var failed = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, string.Format(NoAlternativeName, Punycode));

        var named = TcpConnector.NamingHostAsTyped(failed, target);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, named.ExitCode);
        Assert.AreEqual(string.Format(NoAlternativeName, "café.test"), named.ErrorMessage);
    }

    [TestMethod]
    public void NamingHostAsTyped_HandshakeToAServerNameOverridingTheHost_NamesThatServerNameAsTypedToo()
    {
        var target = new ConnectTarget("localhost", 389, UseTls: true) { TlsServerName = "xn--ldap.test", TlsDisplayHost = "ldäp.test" };
        var message = string.Format(NoAlternativeName, "xn--ldap.test");

        var named = TcpConnector.NamingHostAsTyped(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, message), target);

        Assert.AreEqual(string.Format(NoAlternativeName, "ldäp.test"), named.ErrorMessage);
    }

    [TestMethod]
    public void NamingHostAsTyped_TargetWithNoTypedHost_KeepsTheMessage()
    {
        var target = new ConnectTarget(Punycode, 443, UseTls: true);
        var failed = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, string.Format(NoAlternativeName, Punycode));

        Assert.AreSame(failed, TcpConnector.NamingHostAsTyped(failed, target));
    }

    [TestMethod]
    public void NamingHostAsTyped_SuccessfulHandshake_IsKept()
    {
        var target = new ConnectTarget(Punycode, 443, UseTls: true) { TlsDisplayHost = "café.test" };
        var connected = ConnectResult.Connected(new Fakes.FakeConnection(), null);

        Assert.AreSame(connected, TcpConnector.NamingHostAsTyped(connected, target));
    }
}
