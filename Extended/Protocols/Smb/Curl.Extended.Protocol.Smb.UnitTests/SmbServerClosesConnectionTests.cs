using System.Net;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins BL-7032 (ADR-1744): a server that closes the connection while a reply is still owed
/// ends the transfer with exit 56 at once, at every step of a download, with or without
/// <c>-m</c>.
/// </summary>
[TestClass]
public sealed class SmbServerClosesConnectionTests
{
    private static readonly byte[][] DownloadReplies =
    [
        SmbRecordedExchange.NegotiateResponse,
        SmbRecordedExchange.SessionSetupAccepted,
        SmbRecordedExchange.TreeConnectAccepted,
        SmbRecordedExchange.OpenAccepted,
        SmbRecordedExchange.ReadAccepted,
        SmbRecordedExchange.CloseAccepted,
        SmbRecordedExchange.TreeDisconnectAccepted,
    ];

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(0, true)]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    [DataRow(4, false)]
    [DataRow(5, false)]
    [DataRow(6, false)]
    public async Task ExecuteAsync_ServerClosesAfterSomeReplies_EndsWithExit56(int replies, bool partOfTheNextReply)
    {
        byte[][] sent = DownloadReplies[..replies];
        if (partOfTheNextReply)
        {
            sent = [.. sent, DownloadReplies[replies][..3]];
        }

        // The limit only turns a wait on the closed connection into a failed test.
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(SmbRecordedExchange.DownloadUrl),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("User", "Password"),
            CancellationToken = limit.Token,
        };
        var handler = new SmbProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(sent))),
            SmbCurlOperatingSystem.Linux);

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Failure when receiving data from the peer", result.ErrorMessage);
    }
}
