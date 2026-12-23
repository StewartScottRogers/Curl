using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>STD-589 (BL-7058): the <c>-v</c> lines around POP3 failures, measured with curl 8.24.0.</summary>
[TestClass]
public sealed class FitnessStd589Tests
{
    private static async Task<List<string>> InfoLinesAsync(string replies, NetworkCredential? credentials = null)
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18579/1"),
            Output = Stream.Null,
            Credentials = credentials,
            Events = events,
        };
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)]);
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        await handler.ExecuteAsync(context);
        return events.Info;
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyCutOff_ClosesTheConnection()
    {
        List<string> info = await InfoLinesAsync("+OK ready\r\n+OK\r\nUSER\r\n.\r\n+OK\r\nabc\r\n");

        Assert.AreEqual("closing connection #0", info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlCharacterInTheUser_WritesCurlsLine()
    {
        List<string> info = await InfoLinesAsync(string.Empty, new NetworkCredential("u\r\n", "p"));

        CollectionAssert.AreEqual(new[] { "control code detected in credentials" }, info);
    }
}
