using System.Net;
using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// What a server that drops an <c>ldaps</c> connection without <c>close_notify</c> ends the transfer with, as curl 8.24.0 does
/// (measured, BL-7344): the OpenLDAP build keeps its exit code, prints the TLS library's own text and writes its own after it
/// under <c>-v</c>; WinLDAP makes its own connection, so its text is the same as for any other close.
/// </summary>
[TestClass]
public sealed class LdapMissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    private const string BindSuccess1 = "30 0c 02 01 01 61 07 0a 01 00 04 00 04 00";

    private const string EntryDcA = "30 18 02 01 02 64 13 04 04 64 63 3d 61 30 0b 30 09 04 02 63 6e 31 03 04 01 78";

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapDroppedInsteadOfTheBindResponse_ExitsCouldntConnectWithTheTlsText()
    {
        (TransferResult result, List<string> lines, _) = await RunAsync(LdapDialect.OpenLdap);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntConnect, MissingCloseNotify), result);
        CollectionAssert.AreEqual(
            new[] { MissingCloseNotify, "LDAP local: connecting ldap_result Can't contact LDAP server", "closing connection #0" },
            lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapDroppedAfterAnEntry_WritesTheEntryAndExitsRecvErrorWithTheTlsText()
    {
        (TransferResult result, List<string> lines, string output) = await RunAsync(LdapDialect.OpenLdap, BindSuccess1, EntryDcA);

        Assert.AreEqual(new TransferResult(CurlExitCode.RecvError, 18, MissingCloseNotify), result);
        Assert.AreEqual("DN: dc=a\n\tcn: x\n\n\n", output);
        CollectionAssert.AreEqual(
            new[] { MissingCloseNotify, "LDAP local: search ldap_result Can't contact LDAP server", "closing connection #0" },
            lines[^3..]);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapDroppedAfterTheBind_KeepsWinLdapsText()
    {
        (TransferResult result, List<string> lines, _) = await RunAsync(LdapDialect.WinLdap, BindSuccess1);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapSearchFailed, "LDAP remote: Server Down"), result);
        CollectionAssert.DoesNotContain(lines, MissingCloseNotify);
    }

    private static async Task<(TransferResult Result, List<string> Lines, string Output)> RunAsync(LdapDialect dialect, params string[] replies)
    {
        var events = new RecordingTransferEvents();
        var output = new MemoryStream();
        var connection = new ResettingConnection(int.MaxValue, [.. replies.Select(Hex.Bytes)]) { ReadFailure = new MissingCloseNotifyException(MissingCloseNotify) };
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), dialect);

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ldaps://127.0.0.1/x"),
            Output = output,
            Credentials = new NetworkCredential("cn=u", "p"),
            Events = events,
        });

        return (result, events.Lines, Encoding.Latin1.GetString(output.ToArray()));
    }
}
