using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// STD-604: the OpenLDAP build of curl 8.24.0 refuses an <c>ldap://</c> URL with exit 3, <c>LDAP local: bad URL</c>,
/// before it connects when <c>-u</c> gives an empty user name (measured on Linux, 2026-12-24). The Windows build does
/// not.
/// </summary>
[TestClass]
public sealed class FitnessStd604Tests
{
    [TestMethod]
    [DataRow("ldap://127.0.0.1/dc=example", "", DisplayName = "-u :")]
    [DataRow("ldaps://127.0.0.1/dc=example?uid", "p", DisplayName = "-u :p over ldaps")]
    public async Task ExecuteAsync_OpenLdapUserNameGivenEmpty_FailsWithExit3WithoutConnecting(string url, string password)
    {
        var connector = new CountingConnector();

        TransferResult result = await new LdapProtocolHandler(connector, LdapDialect.OpenLdap).ExecuteAsync(Context(url, password));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.UrlMalformat, "LDAP local: bad URL"), result);
        Assert.AreEqual(0, connector.Calls);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapUserNameGivenEmpty_Connects()
    {
        var connector = new CountingConnector();

        await new LdapProtocolHandler(connector, LdapDialect.WinLdap).ExecuteAsync(Context("ldap://127.0.0.1/dc=example", ""));

        Assert.AreEqual(1, connector.Calls);
    }

    private static TransferContext Context(string url, string password) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        Credentials = new NetworkCredential(string.Empty, password),
        UserNameGivenEmpty = true,
    };

    private sealed class CountingConnector : IConnector
    {
        public int Calls { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server"));
        }
    }
}
