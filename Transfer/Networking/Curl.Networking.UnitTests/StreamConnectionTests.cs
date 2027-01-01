using System.Net;
using System.Net.Sockets;

using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Drives <see cref="StreamConnection" /> over a <see cref="MemoryStream" />, so every
/// member is covered without a socket.
/// </summary>
[TestClass]
public sealed class StreamConnectionTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Constructor_WithNullStream_ThrowsArgumentNullException()
    {
        Diagnostics.Arrange("stream", null);

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => new StreamConnection(null!, null));

        Diagnostics.Act("exception", exception.GetType().Name);
        Diagnostics.Assert("parameter name", "stream", exception.ParamName);

        Assert.AreEqual("stream", exception.ParamName);
    }

    [TestMethod]
    public async Task Properties_ReportPlaintextAndTheGivenEndPoints()
    {
        var endPoint = new IPEndPoint(IPAddress.Loopback, 80);
        var localEndPoint = new IPEndPoint(IPAddress.Loopback, 50000);
        await using var connection = new StreamConnection(new MemoryStream(), endPoint, localEndPoint);

        Diagnostics.Arrange("remote end point", endPoint);
        Diagnostics.Arrange("local end point", localEndPoint);
        Diagnostics.Act("is secure", connection.IsSecure);
        Diagnostics.Act("remote, local", $"{connection.RemoteEndPoint}, {connection.LocalEndPoint}");
        Diagnostics.Assert("is secure", false, connection.IsSecure);
        Diagnostics.Assert("remote end point", endPoint, connection.RemoteEndPoint);
        Diagnostics.Assert("local end point", localEndPoint, connection.LocalEndPoint);

        Assert.IsFalse(connection.IsSecure);
        Assert.AreSame(endPoint, connection.RemoteEndPoint);
        Assert.AreSame(localEndPoint, connection.LocalEndPoint);
    }

    [TestMethod]
    public async Task LocalEndPoint_WhenNotGiven_IsNull()
    {
        Diagnostics.Arrange("local end point", null);

        await using var connection = new StreamConnection(new MemoryStream(), null);

        Diagnostics.Act("local end point", connection.LocalEndPoint);
        Diagnostics.Assert("local end point", null, connection.LocalEndPoint);

        Assert.IsNull(connection.LocalEndPoint);
    }

    [TestMethod]
    public async Task HasPeerClosed_OverAStreamWithNoSocket_IsFalse()
    {
        Diagnostics.Arrange("stream", "memory stream, no socket to ask");

        await using var connection = new StreamConnection(new MemoryStream(), null);

        Diagnostics.Act("has peer closed", connection.HasPeerClosed);
        Diagnostics.Assert("has peer closed", false, connection.HasPeerClosed);

        Assert.IsFalse(connection.HasPeerClosed);
    }

    [TestMethod]
    public async Task HasInputPending_OverAStreamWithNoSocket_IsFalse()
    {
        Diagnostics.Arrange("stream", "memory stream, no socket to ask");

        await using var connection = new StreamConnection(new MemoryStream(), null);

        Diagnostics.Act("has input pending", connection.HasInputPending);
        Diagnostics.Assert("has input pending", false, connection.HasInputPending);

        Assert.IsFalse(connection.HasInputPending);
    }

    [TestMethod]
    public async Task ReadAsync_ReturnsTheStreamsBytesThenZero()
    {
        await using var connection = new StreamConnection(new MemoryStream([1, 2, 3]), null);
        var buffer = new byte[8];

        Diagnostics.Arrange("stream bytes", "01 02 03");
        Diagnostics.Arrange("buffer length", buffer.Length);

        var read = await connection.ReadAsync(buffer, CancellationToken.None);
        var afterEnd = await connection.ReadAsync(buffer, CancellationToken.None);

        Diagnostics.Act("first read count", read);
        Diagnostics.Act("second read count", afterEnd);
        Diagnostics.Bytes("buffer[..3]", buffer.AsSpan(0, 3));
        Diagnostics.Assert("first read count", 3, read);
        Diagnostics.Assert("second read count", 0, afterEnd);

        Assert.AreEqual(3, read);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, buffer[..3]);
        Assert.AreEqual(0, afterEnd);
    }

    [TestMethod]
    public async Task WriteAsyncAndFlushAsync_PutTheBytesOnTheStream()
    {
        var stream = new MemoryStream();
        var connection = new StreamConnection(stream, null);

        Diagnostics.Arrange("written bytes", "04 05");

        await connection.WriteAsync(new byte[] { 4, 5 }, CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);

        Diagnostics.Act("stream length", stream.Length);
        Diagnostics.Bytes("stream", stream.ToArray());
        Diagnostics.Assert("stream length", 2L, stream.Length);

        CollectionAssert.AreEqual(new byte[] { 4, 5 }, stream.ToArray());
        await connection.DisposeAsync();
    }

    [TestMethod]
    public async Task DisposeAsync_DisposesTheStream()
    {
        var stream = new MemoryStream();
        var connection = new StreamConnection(stream, null);

        Diagnostics.Arrange("stream can read", stream.CanRead);

        await connection.DisposeAsync();

        Diagnostics.Act("stream can read", stream.CanRead);
        Diagnostics.Assert("stream can read", false, stream.CanRead);

        Assert.IsFalse(stream.CanRead);
    }

    // BL-1450: Windows answers a receive issued a few milliseconds after a peer's RST with
    // WSAECONNABORTED; curl's recv sees WSAECONNRESET, so the read reports the reset.
    [TestMethod]
    public async Task ReadAsync_WhenTheReadIsAbortedAndAbortsAreReportedAsResets_FailsWithConnectionReset()
    {
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null) { ReportsAbortedReadAsReset = true };

        Diagnostics.Arrange("read failure, reports abort as reset", "ConnectionAborted, true");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        var socketError = ((SocketException)failure.InnerException!).SocketErrorCode;
        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Act("socket error", socketError);
        Diagnostics.Assert("socket error", SocketError.ConnectionReset, socketError);
        Diagnostics.Assert("message", "Unable to read data.", failure.Message);

        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
        Assert.AreEqual("Unable to read data.", failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheReadIsAbortedAndAbortsAreNotReportedAsResets_FailsWithTheAbort()
    {
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null) { ReportsAbortedReadAsReset = false };

        Diagnostics.Arrange("read failure, reports abort as reset", "ConnectionAborted, false");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is the abort", true, ReferenceEquals(aborted, failure));

        Assert.AreSame(aborted, failure);
    }

    [TestMethod]
    [DataRow(false, false, 0, DisplayName = "no rewrite, nothing read yet")]
    [DataRow(false, true, 0, DisplayName = "no rewrite, after a read")]
    [DataRow(true, false, 1, DisplayName = "rewrite, nothing read yet")]
    [DataRow(true, true, 1, DisplayName = "rewrite, after a read")]
    public async Task WriteAsync_ChecksTheSocketBeforeWritingOnlyWhenAbortsAreReportedAsResets(bool reportsAbortAsReset, bool readFirst, int expectedChecks)
    {
        // BL-5939: on Linux the check's peek takes a reset socket's pending error, so the write
        // would report EPIPE (32) where curl reports ECONNRESET (104).
        int checks = 0;
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadOnceThenFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = reportsAbortAsReset,
            HasUnreadBytesOrEndBeforeWrite = _ => ++checks > 0,
            HasUnreadBytesBeforeFirstRead = _ => ++checks > 0,
        };
        if (readFirst)
        {
            await connection.ReadAsync(new byte[8], CancellationToken.None);
        }

        Diagnostics.Arrange("reports abort as reset, read first", $"{reportsAbortAsReset}, {readFirst}");

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);

        Diagnostics.Act("checks run", checks);
        Diagnostics.Assert("checks run", expectedChecks, checks);

        Assert.AreEqual(expectedChecks, checks);
    }

    [TestMethod]
    public async Task ReadAsync_WhenThePeerHadSentUnreadBytesBeforeTheWriteAndTheReadIsAborted_FailsWithTheAbort()
    {
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = true,
            HasUnreadBytesOrEndBeforeWrite = _ => true,
            HasUnreadBytesBeforeFirstRead = _ => true,
        };

        Diagnostics.Arrange("read failure, reports abort as reset, unread bytes before write", "ConnectionAborted, true, true");

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is the abort", true, ReferenceEquals(aborted, failure));

        Assert.AreSame(aborted, failure);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheServerClosedTheKeptConnectionBeforeTheWriteAndTheReadIsAborted_FailsWithTheAbort()
    {
        // BL-3304: a reused kept connection whose server had sent its FIN; curl 8.22.0 Schannel
        // prints "Recv failure: Connection was aborted" for it.
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        bool peersFinUnread = true;
        await using var connection = new StreamConnection(new ReadOnceThenFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = true,
            HasUnreadBytesOrEndBeforeWrite = _ => peersFinUnread,
        };
        await connection.ReadAsync(new byte[8], CancellationToken.None);

        Diagnostics.Arrange("read failure, reports abort as reset, peer's FIN unread before write", "ConnectionAborted, true, true");

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());
        string words = Curl.Protocol.Abstractions.CurlSocketErrorText.ReceiveFailure(failure, isWindows: true)!;

        Diagnostics.Act("words", words);
        Diagnostics.Assert("words", "Recv failure: Connection was aborted", words);

        Assert.AreEqual("Recv failure: Connection was aborted", words);
    }

    [TestMethod]
    public async Task ReadAsync_WhenOnlyThePeersFinWasUnreadAtTheFirstWriteAndTheReadIsAborted_FailsWithConnectionReset()
    {
        // BL-5259: a peer that resets right after accepting looks like a FIN until the request is written.
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = true,
            HasUnreadBytesOrEndBeforeWrite = _ => true,
            HasUnreadBytesBeforeFirstRead = _ => false,
        };

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheOnlyEarlierReadReturnedZeroBytesAndTheFinWasUnreadAtTheWrite_FailsWithConnectionReset()
    {
        // AF-0917: a zero-byte (end-of-stream) read is not a byte read, so the connection still counts as fresh.
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadZeroThenFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = true,
            HasUnreadBytesOrEndBeforeWrite = _ => true,
            HasUnreadBytesBeforeFirstRead = _ => false,
        };
        int read = await connection.ReadAsync(new byte[8], CancellationToken.None);

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Assert.AreEqual(0, read);
        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_WhenNoBytesWereUnreadBeforeTheWriteAndTheReadIsAborted_FailsWithConnectionReset()
    {
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null)
        {
            ReportsAbortedReadAsReset = true,
            HasUnreadBytesOrEndBeforeWrite = _ => false,
        };

        Diagnostics.Arrange("read failure, reports abort as reset, unread bytes before write", "ConnectionAborted, true, false");

        await connection.WriteAsync(new byte[] { 0x47 }, CancellationToken.None);
        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());
        var socketError = ((SocketException)failure.InnerException!).SocketErrorCode;

        Diagnostics.Act("socket error", socketError);
        Diagnostics.Assert("socket error", SocketError.ConnectionReset, socketError);

        Assert.AreEqual(SocketError.ConnectionReset, socketError);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheFirstReceiveIsReset_FailsWithConnectionReset()
    {
        var reset = new IOException("Unable to read data.", new SocketException((int)SocketError.ConnectionReset));
        await using var connection = new StreamConnection(new ReadFailingStream(reset), null) { ReportsAbortedReadAsReset = true };

        Diagnostics.Arrange("read failure, reports abort as reset", "ConnectionReset, true");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        var socketError = ((SocketException)failure.InnerException!).SocketErrorCode;
        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Act("socket error", socketError);
        Diagnostics.Assert("failure is the reset", true, ReferenceEquals(reset, failure));
        Diagnostics.Assert("socket error", SocketError.ConnectionReset, socketError);

        Assert.AreSame(reset, failure);
        Assert.AreEqual(SocketError.ConnectionReset, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheFailureIsNoSocketError_FailsWithItUnchanged()
    {
        var other = new IOException("Disk gone.");
        await using var connection = new StreamConnection(new ReadFailingStream(other), null) { ReportsAbortedReadAsReset = true };

        Diagnostics.Arrange("read failure, reports abort as reset", "IOException without a socket error, true");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is unchanged", true, ReferenceEquals(other, failure));

        Assert.AreSame(other, failure);
    }

    [TestMethod]
    public async Task ReadAsync_WhenItsCancelledReadIsReportedAsAnAbortedOperation_ThrowsOperationCanceledException()
    {
        // BL-7690: on Windows a cancel that meets a socket read as it starts ends it this way.
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.OperationAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Diagnostics.Arrange("read failure, token cancelled", "OperationAborted, true");

        var canceled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => connection.ReadAsync(new byte[8], cancellation.Token).AsTask());

        Diagnostics.Act("exception", canceled.GetType().Name);
        Diagnostics.Assert("carries the read's token", cancellation.Token, canceled.CancellationToken);

        Assert.AreEqual(cancellation.Token, canceled.CancellationToken);
        Assert.AreSame(aborted, canceled.InnerException);
    }

    [TestMethod]
    public async Task ReadAsync_WhenAnUncancelledReadFailsAsAnAbortedOperation_FailsWithItUnchanged()
    {
        var aborted = new IOException("Unable to read data.", new SocketException((int)SocketError.OperationAborted));
        await using var connection = new StreamConnection(new ReadFailingStream(aborted), null);

        Diagnostics.Arrange("read failure, token cancelled", "OperationAborted, false");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], CancellationToken.None).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is unchanged", true, ReferenceEquals(aborted, failure));

        Assert.AreSame(aborted, failure);
    }

    [TestMethod]
    [DataRow(null, DisplayName = "no socket error")]
    [DataRow(SocketError.ConnectionReset, DisplayName = "a reset")]
    public async Task ReadAsync_WhenACancelledReadFailsOtherwise_FailsWithItUnchanged(SocketError? socketError)
    {
        var other = new IOException("Unable to read data.", socketError is { } code ? new SocketException((int)code) : null);
        await using var connection = new StreamConnection(new ReadFailingStream(other), null);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Diagnostics.Arrange("socket error, token cancelled", $"{socketError}, true");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.ReadAsync(new byte[8], cancellation.Token).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is unchanged", true, ReferenceEquals(other, failure));

        Assert.AreSame(other, failure);
    }

    [TestMethod]
    public async Task WriteAsync_WhenItsCancelledWriteIsReportedAsAnAbortedOperation_ThrowsOperationCanceledException()
    {
        // BL-7691: on Windows a cancel that meets a socket write as it starts ends it this way.
        var aborted = new IOException("Unable to write data.", new SocketException((int)SocketError.OperationAborted));
        await using var connection = new StreamConnection(new WriteFailingStream(aborted), null) { SendsAsSpaceFrees = false };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Diagnostics.Arrange("write failure, token cancelled", "OperationAborted, true");

        var canceled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => connection.WriteAsync(new byte[8], cancellation.Token).AsTask());

        Diagnostics.Act("exception", canceled.GetType().Name);
        Diagnostics.Assert("carries the write's token", cancellation.Token, canceled.CancellationToken);

        Assert.AreEqual(cancellation.Token, canceled.CancellationToken);
        Assert.AreSame(aborted, canceled.InnerException);
    }

    [TestMethod]
    public async Task WriteAsync_WhenCancelledWhileSendingAsSpaceFrees_ThrowsOperationCanceledExceptionWithoutSending()
    {
        // Linux's path: the token is checked before each send, so no send is left to be aborted.
        var reset = new IOException("Unable to write data.", new SocketException((int)SocketError.ConnectionReset));
        await using var connection = new StreamConnection(new WriteFailingStream(reset), null) { SendsAsSpaceFrees = true };
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Diagnostics.Arrange("sends as space frees, token cancelled", "true, true");

        var canceled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => connection.WriteAsync(new byte[8], cancellation.Token).AsTask());

        Diagnostics.Act("exception", canceled.GetType().Name);
        Diagnostics.Assert("carries the write's token", cancellation.Token, canceled.CancellationToken);

        Assert.AreEqual(cancellation.Token, canceled.CancellationToken);
    }

    [TestMethod]
    [DataRow(SocketError.OperationAborted, false, DisplayName = "an aborted operation, not cancelled")]
    [DataRow(SocketError.ConnectionReset, true, DisplayName = "a reset, cancelled")]
    public async Task WriteAsync_WhenItFailsOtherwise_FailsWithItUnchanged(SocketError socketError, bool cancel)
    {
        var other = new IOException("Unable to write data.", new SocketException((int)socketError));
        await using var connection = new StreamConnection(new WriteFailingStream(other), null) { SendsAsSpaceFrees = false };
        using var cancellation = new CancellationTokenSource();
        if (cancel)
        {
            await cancellation.CancelAsync();
        }

        Diagnostics.Arrange("socket error, token cancelled", $"{socketError}, {cancel}");

        var failure = await Assert.ThrowsExactlyAsync<IOException>(() => connection.WriteAsync(new byte[8], cancellation.Token).AsTask());

        Diagnostics.Act("exception", failure.GetType().Name);
        Diagnostics.Assert("failure is unchanged", true, ReferenceEquals(other, failure));

        Assert.AreSame(other, failure);
    }

    [TestMethod]
    public async Task WriteAsync_WhenAHeldUpWriteSucceeds_CompletesWithIt()
    {
        var sent = new TaskCompletionSource();
        await using var connection = new StreamConnection(new HeldUpWriteStream(sent.Task), null) { SendsAsSpaceFrees = false };

        var write = connection.WriteAsync(new byte[8], CancellationToken.None).AsTask();
        var completedWhileHeld = write.IsCompleted;
        sent.SetResult();
        await write;

        Diagnostics.Arrange("write", "held up, then sent");
        Diagnostics.Assert("completed while held up", false, completedWhileHeld);

        Assert.IsFalse(completedWhileHeld);
    }

    /// <summary>A stream whose every write completes when the given task does.</summary>
    private sealed class HeldUpWriteStream(Task sent) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(sent);
    }

    /// <summary>A stream whose every write fails with the given exception.</summary>
    private sealed class WriteFailingStream(IOException failure) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromException(failure);
    }

    /// <summary>A stream whose first read returns one byte and every later read fails with the given exception.</summary>
    private sealed class ReadOnceThenFailingStream(IOException failure) : MemoryStream
    {
        private bool _served;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_served)
            {
                return ValueTask.FromException<int>(failure);
            }

            _served = true;
            buffer.Span[0] = 0x47;
            return ValueTask.FromResult(1);
        }
    }

    /// <summary>A stream whose first read returns zero bytes and every later read fails with the given exception.</summary>
    private sealed class ReadZeroThenFailingStream(IOException failure) : MemoryStream
    {
        private bool _served;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_served)
            {
                return ValueTask.FromException<int>(failure);
            }

            _served = true;
            return ValueTask.FromResult(0);
        }
    }

    /// <summary>A stream whose every read fails with the given exception.</summary>
    private sealed class ReadFailingStream(IOException failure) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromException<int>(failure);
    }
}
