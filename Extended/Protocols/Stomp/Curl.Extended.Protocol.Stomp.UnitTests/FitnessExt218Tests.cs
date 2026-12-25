using System.Text;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp.UnitTests;

/// <summary>
/// EXT-218: a message is acknowledged only when the output confirms it delivered the body, even when its writes and
/// ordinary flushes succeed and the loss shows only to a confirming flush.
/// </summary>
[TestClass]
public sealed class FitnessExt218Tests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    private const string Message = "MESSAGE\nsubscription:0\nmessage-id:1\nack:a-1\n\nabc\0";

    [TestMethod]
    public async Task ExecuteAsync_OutputLosesTheBodyWithoutFailingTheWrite_EndsWithWriteErrorAndDoesNotAcknowledge()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, Message);

        TransferResult result = await ExecuteAsync(connection, new BufferingOutput { LosesTheBytes = true });

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 3 returned 0", result.ErrorMessage);
        Assert.IsFalse(connection.WrittenText.Any(frame => frame.StartsWith("ACK", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputDelivers_AcknowledgesAfterTheConfirmingFlush()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, Message);
        BufferingOutput output = new() { Connection = connection };

        TransferResult result = await ExecuteAsync(connection, output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("abc", Encoding.UTF8.GetString(output.ToArray()));
        // CONNECT and SUBSCRIBE only: the ACK was not yet sent when the body was confirmed.
        Assert.AreEqual(2, output.FramesSentBeforeConfirmation);
        Assert.AreEqual("ACK\nid:a-1\n\n\0", connection.WrittenText.Last());
    }

    private static async Task<TransferResult> ExecuteAsync(ScriptedStompConnection connection, Stream output) =>
        await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("stomp://broker/q"), Output = output });

    /// <summary>An output whose writes always succeed, as a buffered one's do; only a confirming flush tells of a loss.</summary>
    private sealed class BufferingOutput : MemoryStream
    {
        public bool LosesTheBytes { get; init; }

        public ScriptedStompConnection? Connection { get; init; }

        public int FramesSentBeforeConfirmation { get; private set; }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (!OutputDeliveryConfirmation.IsRequested)
            {
                return Task.CompletedTask;
            }

            FramesSentBeforeConfirmation = Connection?.Writes.Count ?? 0;
            return LosesTheBytes ? Task.FromException(new IOException("lost")) : Task.CompletedTask;
        }
    }
}
