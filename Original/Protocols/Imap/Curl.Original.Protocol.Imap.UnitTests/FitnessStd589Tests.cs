using System.Net;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>STD-589 (BL-7058): the <c>-v</c> line for credentials holding a control character, measured with curl 8.24.0.</summary>
[TestClass]
public sealed class FitnessStd589Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ControlCharacterInTheUser_WritesCurlsLine()
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18579/INBOX"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("u\r\n", "p"),
            Events = events,
        };
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(new ScriptedConnection())), new QueuedTlsProvider());

        await handler.ExecuteAsync(context);

        CollectionAssert.AreEqual(new[] { "control code detected in credentials" }, events.Info);
    }
}
