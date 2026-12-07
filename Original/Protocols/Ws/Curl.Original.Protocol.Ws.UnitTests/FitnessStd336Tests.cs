using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins what happens when the connection ends inside a frame (fitness finding STD-336, BL-6490): curl 8.23.0
/// (<c>C:\Windows\System32\curl.exe</c>, measured 2026-12-07 against a loopback WebSocket mock) exits 56 with
/// <c>[WS] decode ended with incomplete frame</c> for a cut-off payload, a header claiming 2^40 bytes, a lone first
/// head byte and a half 16-bit length, writing the payload bytes that arrived (100 for the cut-off frame, none for a
/// bare head); a connection that ends between frames, or after a whole non-final frame, still exits 0.
/// </summary>
[TestClass]
public sealed class FitnessStd336Tests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly ScriptedRandomSource MeasuredMask = new(0x44, 0x22, 0x90, 0xaf);

    [TestMethod]
    [DataRow("82 7e 03 e8", 100, 100, DisplayName = "binary frame of 1000 bytes cut after 100")]
    [DataRow("81 7e 03 e8", 100, 100, DisplayName = "text frame of 1000 bytes cut after 100")]
    [DataRow("82 7f 00 00 01 00 00 00 00 00", 0, 0, DisplayName = "head claiming 2^40 bytes, no payload")]
    [DataRow("82", 0, 0, DisplayName = "first head byte alone")]
    [DataRow("82 7e 03", 0, 0, DisplayName = "half of a 16-bit length")]
    public async Task ReceiveAsync_ConnectionEndsInsideAFrame_WritesWhatArrivedThenFailsWith56(string head, int payloadBytes, int expectedOutput)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        byte[] read = [.. Hex(head), .. new byte[payloadBytes]];
        var output = new List<byte>();
        diagnostics.Arrange("server read, then close", $"{head} + {payloadBytes} payload bytes");

        WsTransferException failure = await Assert.ThrowsExactlyAsync<WsTransferException>(
            async () => await new WsFrameReceiver(new ScriptedConnection(read), MeasuredMask, NoTransferProgress.Instance, NoTransferEvents.Instance).ReceiveAsync(ReadOnlyMemory<byte>.Empty, Collect(output), CancellationToken.None));

        diagnostics.Assert("exit code", CurlExitCode.RecvError, failure.ExitCode);
        diagnostics.Assert("message", "[WS] decode ended with incomplete frame", failure.Message);
        diagnostics.Assert("output count", expectedOutput, output.Count);
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual("[WS] decode ended with incomplete frame", failure.Message);
        Assert.IsTrue(failure.IsFrameViolation);
        Assert.HasCount(expectedOutput, output);
    }

    [TestMethod]
    [DataRow("82 05 74 74 74 74 74", DisplayName = "whole binary frame")]
    [DataRow("82 05 74 74 74 74 74 88 02 03 e8", DisplayName = "whole frame then a close frame")]
    [DataRow("02 03 74 74 74", DisplayName = "whole non-final frame")]
    [DataRow("", DisplayName = "no frame at all")]
    public async Task ReceiveAsync_ConnectionEndsBetweenFrames_Succeeds(string read)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server read, then close", read);
        var receiver = new WsFrameReceiver(new ScriptedConnection(Hex(read)), MeasuredMask, NoTransferProgress.Instance, NoTransferEvents.Instance);

        await receiver.ReceiveAsync(ReadOnlyMemory<byte>.Empty, Collect([]), CancellationToken.None);

        diagnostics.Assert("bytes received", (long)Hex(read).Length, receiver.BytesReceived);
        Assert.AreEqual((long)Hex(read).Length, receiver.BytesReceived);
    }

    [TestMethod]
    public async Task ReceiveAsync_RawModeEndsMidStream_Succeeds()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server read, then close", "82 7e 03 e8, raw mode decodes nothing");
        var receiver = new WsFrameReceiver(new ScriptedConnection(Hex("82 7e 03 e8")), MeasuredMask, NoTransferProgress.Instance, NoTransferEvents.Instance, rawMode: true);

        await receiver.ReceiveAsync(ReadOnlyMemory<byte>.Empty, Collect([]), CancellationToken.None);

        diagnostics.Assert("bytes received", 4L, receiver.BytesReceived);
        Assert.AreEqual(4L, receiver.BytesReceived);
    }

    private static Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> Collect(List<byte> output) =>
        (payload, _) =>
        {
            output.AddRange(payload.ToArray());
            return ValueTask.CompletedTask;
        };

    private static byte[] Hex(string pairs) => Convert.FromHexString(pairs.Replace(" ", string.Empty, StringComparison.Ordinal));
}
