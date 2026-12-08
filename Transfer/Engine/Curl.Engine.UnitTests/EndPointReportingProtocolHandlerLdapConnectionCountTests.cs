using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-347 (BL-6502): an ldap or ldaps transfer counts one connection in <c>%{num_connects}</c> however many
/// the handler opens, as curl 8.23.0 on Windows prints 1 while WinLDAP binds and searches on a second connection of
/// its own beside curl's idle one (measured against a loopback LDAP stand-in that logged both connections).
/// </summary>
[TestClass]
public sealed class EndPointReportingProtocolHandlerLdapConnectionCountTests
{
    private static readonly IPEndPoint Local = new(IPAddress.Loopback, 64515);

    private static readonly IPEndPoint Remote = new(IPAddress.Loopback, 389);

    [TestMethod]
    [DataRow("ldap")]
    [DataRow("ldaps")]
    public async Task ExecuteAsync_LdapHandlerOpensCurlsConnectionAndWinLdapsOwn_CountsOne(string scheme)
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, _ =>
            {
                recorder.Record(Local, Remote);
                recorder.Record(Local, Remote);
                return ValueTask.FromResult(TransferResult.Success(0));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf($"{scheme}://h/ou=t?ou?base"));

        Assert.AreEqual(1, result.Report!.ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_FtpHandlerOpensTwoConnections_StillCountsTwo()
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("ftp", _ =>
            {
                recorder.Record(Local, Remote);
                recorder.Record(Local, Remote);
                return ValueTask.FromResult(TransferResult.Success(0));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf("ftp://h/a"));

        Assert.AreEqual(2, result.Report!.ConnectionCount);
    }

    private static TransferContext ContextOf(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
    };
}
