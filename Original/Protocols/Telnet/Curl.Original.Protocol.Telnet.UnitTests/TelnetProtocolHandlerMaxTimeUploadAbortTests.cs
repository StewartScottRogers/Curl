using System.Net;
using Curl.Original.Protocol.Telnet.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins what <c>-m</c> ends a <c>telnet://</c> session with while its upload, standard input, is still
/// being read, as curl 8.24.0 does (gap finding GF-0149, upstream test1548, BL-6848): the tool's
/// read callback notices <c>-m</c> first, so <c>-v</c> shows <c>operation aborted by callback</c>
/// then <c>Time-out</c>, and the error line, its buffer cleared, says <c>Timeout was reached</c>
/// (the generic text, not echoed under -v). An empty declared-size upload keeps <c>Time-out</c>.
/// </summary>
[TestClass]
public sealed class TelnetProtocolHandlerMaxTimeUploadAbortTests
{
    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesWhileTheUploadIsStillBeingRead_AbortsByCallbackThenTimesOutWithTheGenericText()
    {
        (TransferResult result, List<string> transcript) = await RunAsync(new NeverEndingUploadStream());

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "<= x", "* operation aborted by callback", "* Time-out", "* shutting down connection #0" },
            transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesAfterADeclaredSizeUploadWasReadToItsEnd_KeepsTheTimeOutMessage()
    {
        // The reply is read and handled before the upload is polled once, and an empty MemoryStream read completes
        // at once, so the upload has ended before the connection's second read moves the clock: no poll-order race.
        (TransferResult result, List<string> transcript) = await RunAsync(new MemoryStream(), uploadSizeIsDeclared: true);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Time-out", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "<= x", "* Time-out", "* shutting down connection #0" }, transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesAfterANonEmptyDeclaredSizeUploadWasReadToItsEnd_AbortsByCallback()
    {
        // STD-505: curl 8.24.0 with a non-empty -T file prints "Timeout was reached"; only an empty one says "Time-out".
        (TransferResult result, List<string> transcript) = await RunAsync(new MemoryStream([1, 2, 3]), uploadSizeIsDeclared: true);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "<= x", "* operation aborted by callback", "* Time-out", "* shutting down connection #0" },
            transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesAfterASeekableUploadWithNoDeclaredSizeWasReadToItsEnd_StillAbortsByCallback()
    {
        // Standard input redirected from a regular file seeks, but curl's uploadfilesize for it is -1 (BL-6859).
        (TransferResult result, List<string> transcript) = await RunAsync(new MemoryStream(), uploadSizeIsDeclared: false);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "<= x", "* operation aborted by callback", "* Time-out", "* shutting down connection #0" },
            transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesWhileADeclaredSizeUploadIsStillBeingRead_AbortsByCallback()
    {
        (TransferResult result, _) = await RunAsync(new NeverEndingUploadStream(), uploadSizeIsDeclared: true);

        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesAfterStandardInputReachedItsEnd_StillAbortsByCallback()
    {
        // Measured: the reference gave the same text with empty standard input.
        (TransferResult result, List<string> transcript) = await RunAsync(new EmptyUnseekableStream());

        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "<= x", "* operation aborted by callback", "* Time-out", "* shutting down connection #0" },
            transcript);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesWithNoUploadAtAll_KeepsTheTimeOutMessage()
    {
        (TransferResult result, List<string> transcript) = await RunAsync(null);

        Assert.AreEqual("Time-out", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "<= x", "* Time-out", "* shutting down connection #0" }, transcript);
    }

    private static async Task<(TransferResult Result, List<string> Transcript)> RunAsync(Stream? upload, bool uploadSizeIsDeclared = false)
    {
        var clock = new TestClock();
        var events = new TranscriptTransferEvents();
        TransferResult result = await new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(new TimedOutConnection(clock))))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("telnet://h/"),
                Output = new MemoryStream(),
                Upload = upload,
                UploadSizeIsDeclared = uploadSizeIsDeclared,
                MaxTime = TimeSpan.FromSeconds(1),
                TimeProvider = clock,
                Events = events,
            });
        return (result, events.Transcript);
    }

    private sealed class TestClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan duration) => ticks += duration.Ticks;
    }

    /// <summary>A connection that replies one byte, then moves the clock past <c>-m</c> on its next read, which is cancelled.</summary>
    private sealed class TimedOutConnection(TestClock clock) : IConnection
    {
        private bool replied;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!replied)
            {
                replied = true;
                buffer.Span[0] = (byte)'x';
                return ValueTask.FromResult(1);
            }

            clock.Advance(TimeSpan.FromSeconds(1));
            throw new OperationCanceledException();
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Empty standard input: it cannot seek and its first read returns 0.</summary>
    private sealed class EmptyUnseekableStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromResult(0);

        public override int Read(byte[] buffer, int offset, int count) => 0;

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>Standard input nobody types into: a read that never completes.</summary>
    private sealed class NeverEndingUploadStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
