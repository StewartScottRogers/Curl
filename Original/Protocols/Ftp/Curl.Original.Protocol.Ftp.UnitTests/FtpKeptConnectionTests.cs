using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins that a kept FTP control connection sends no <c>QUIT</c> when the connection cache closes
/// it, as curl 8.24.0 stopped sending it (BL-1981, BL-2023, ADR-1646).
/// </summary>
[TestClass]
public sealed class FtpKeptConnectionTests
{
    private const string Transfer =
        "220 ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n" +
        "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n213 1\r\n150 Opening\r\n226 Transfer complete\r\n";

    [TestMethod]
    public async Task ShutDownAsync_AfterATransfer_SendsNothingMoreAndReadsNothing()
    {
        (KeepingConnection control, IConnectionSession kept) = await KeepAsync("221 Bye\r\n"u8.ToArray());
        string sentBefore = Encoding.ASCII.GetString(control.Script.Sent);
        int readsBefore = control.Script.ReadLengths.Count;

        await kept.ShutDownAsync(CancellationToken.None);

        Assert.DoesNotContain("QUIT", Encoding.ASCII.GetString(control.Script.Sent));
        Assert.AreEqual(sentBefore, Encoding.ASCII.GetString(control.Script.Sent));
        Assert.AreEqual(readsBefore, control.Script.ReadLengths.Count);
    }

    private static async Task<(KeepingConnection Control, IConnectionSession Kept)> KeepAsync(params byte[][] afterTransfer)
    {
        var control = new KeepingConnection(new ScriptedConnection([Encoding.ASCII.GetBytes(Transfer), .. afterTransfer]));
        var connector = new QueuedConnector(
            ConnectResult.Connected(control, null, isReused: false),
            ConnectResult.Connected(new ScriptedConnection("x"u8.ToArray())));
        var context = new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18321/f"), Output = new MemoryStream() };

        await new FtpProtocolHandler(connector).ExecuteAsync(context);

        return (control, control.Session!);
    }
}
