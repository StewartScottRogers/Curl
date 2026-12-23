using System.Text;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp.UnitTests;

/// <summary>
/// EXT-235: a subscribed message is declared unrepeatable before it is acknowledged, so <c>--retry</c> keeps it in the
/// <c>-o</c> file (ADR-1692).
/// </summary>
[TestClass]
public sealed class FitnessExt235Tests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    private const string Message = "MESSAGE\nsubscription:0\nmessage-id:1\nack:a-1\n\nabc\0";

    [TestMethod]
    public async Task ExecuteAsync_SubscribedMessage_IsDeclaredUnrepeatableBeforeItsAcknowledgement()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, Message);
        DeclaredOutputStream output = new() { Connection = connection };

        await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("stomp://broker/q"), Output = output });

        Assert.AreEqual("abc", output.Declared);
        // CONNECT and SUBSCRIBE only: the ACK was not yet sent when the body was declared.
        Assert.AreEqual(2, output.FramesSentBeforeDeclaration);
    }

    private sealed class DeclaredOutputStream : MemoryStream
    {
        public required ScriptedStompConnection Connection { get; init; }

        public string Declared { get; private set; } = string.Empty;

        public int FramesSentBeforeDeclaration { get; private set; }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (UnrepeatableOutput.IsDeclared)
            {
                Declared = Encoding.UTF8.GetString(ToArray());
                FramesSentBeforeDeclaration = Connection.Writes.Count;
            }

            return Task.CompletedTask;
        }
    }
}
