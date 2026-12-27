using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins the cause of fitness finding STD-347: the WinLDAP dialect's <c>-u</c> search over plaintext <c>ldap://</c> opens two
/// connections, curl's own idle one and WinLDAP's. curl 8.23.0 counts only the first in <c>%{num_connects}</c> (it prints 1);
/// the engine's <c>EndPointReportingProtocolHandlerLdapConnectionCountTests</c> pin that count.
/// </summary>
[TestClass]
public sealed class FitnessStd347Tests
{
    [TestMethod]
    public async Task ExecuteAsync_WinLdapSearchWithCredentials_OpensCurlsConnectionAndWinLdapsOwnForTheEngineToCountOnce()
    {
        var connector = new Queue<ConnectResult>([ConnectResult.Connected(new ScriptedConnection()), ConnectResult.Connected(new ScriptedConnection(Hex.Bytes("30 0c 02 01 01 61 07 0a 01 00 04 00 04 00"), Hex.Bytes("30 0c 02 01 02 65 07 0a 01 00 04 00 04 00")))]);
        var targets = new List<ConnectTarget>();
        var handler = new LdapProtocolHandler(new ScriptedConnector(targets, connector), LdapDialect.WinLdap);
        var context = new TransferContext { Url = CurlUrl.Parse("ldap://127.0.0.1:21001/dc=bench?ou?base"), Output = new MemoryStream(), Credentials = new NetworkCredential("cn=admin", "admin") };

        await handler.ExecuteAsync(context);

        Assert.HasCount(2, targets);
    }

    private sealed class ScriptedConnector(List<ConnectTarget> targets, Queue<ConnectResult> results) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            targets.Add(target);
            return ValueTask.FromResult(results.Dequeue());
        }
    }
}
