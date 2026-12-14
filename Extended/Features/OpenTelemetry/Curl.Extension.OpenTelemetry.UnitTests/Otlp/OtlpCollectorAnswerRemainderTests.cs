using System.Net;
using System.Text;
using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests.Otlp;

/// <summary>The exporter reads the collector's whole answer before it closes the connection (BL-6740).</summary>
[TestClass]
public sealed class OtlpCollectorAnswerRemainderTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\n";

    [TestMethod]
    [DataRow("Content-Type: application/json\r\nContent-Length: 2\r\n\r\n", "{}", AfterTheAnswer.Stalls, DisplayName = "Content-Length")]
    [DataRow("Transfer-Encoding: chunked\r\n\r\n", "2;x=y\r\n{}\r\nA\r\n0123456789\r\n0\r\nTrailer: 1\r\n\r\n", AfterTheAnswer.Stalls, DisplayName = "chunked, with an extension and a trailer")]
    [DataRow("transfer-encoding: gzip, chunked\r\ncontent-length: 9999\r\n\r\n", "0\r\n\r\n", AfterTheAnswer.Stalls, DisplayName = "chunked wins over Content-Length")]
    [DataRow("Connection: close\r\n\r\n", "{\"partialSuccess\":{}}", AfterTheAnswer.Closes, DisplayName = "until the close")]
    [DataRow("Content-Length: many\r\nno colon\r\nTransfer-Encoding: gzip\r\n\r\n", "{}", AfterTheAnswer.Closes, DisplayName = "no usable length, until the close")]
    public async Task ExportAsync_ABodyThatArrivesAfterTheStatusLine_IsReadToItsEndBeforeTheConnectionCloses(
        string fields, string body, AfterTheAnswer after)
    {
        var connection = new PiecewiseConnection([Ok, fields, body], after);

        Assert.IsNull(await ExportAsync(connection));

        Assert.AreEqual((Ok + fields + body).Length, connection.BytesReadWhenDisposed);
        Assert.AreEqual(after == AfterTheAnswer.Closes, connection.ReadPastTheAnswer);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 204 No Content\r\n", null)]
    [DataRow("HTTP/1.1 304 Not Modified\r\n", "the collector answered HTTP/1.1 304 Not Modified")]
    [DataRow("HTTP/1.1 199 Early\r\n", "the collector answered HTTP/1.1 199 Early")]
    public async Task ExportAsync_AStatusThatHasNoBody_StopsAtTheEndOfTheHeaderFields(string statusLine, string? expected)
    {
        var connection = new PiecewiseConnection([statusLine, "Server: x\r\n\r\n"], AfterTheAnswer.Stalls);

        Assert.AreEqual(expected, await ExportAsync(connection));

        Assert.IsFalse(connection.ReadPastTheAnswer);
    }

    [TestMethod]
    public async Task ExportAsync_ARefusal_IsReadToItsEndAndKeepsItsReason()
    {
        var connection = new PiecewiseConnection(["HTTP/1.1 400 Bad Request\r\n", "Content-Length: 3\r\n\r\n", "bad"], AfterTheAnswer.Stalls);

        Assert.AreEqual("the collector answered HTTP/1.1 400 Bad Request", await ExportAsync(connection));

        Assert.AreEqual(50, connection.BytesReadWhenDisposed);
    }

    [TestMethod]
    [DataRow("Content-Length: 5\r\n\r\n{}", DisplayName = "in the body")]
    [DataRow("Content-Le", DisplayName = "in the header fields")]
    [DataRow("Transfer-Encoding: chunked\r\n\r\n2\r\n{}\r\n", DisplayName = "before the last chunk")]
    public async Task ExportAsync_TheRestOfAnAcceptedAnswerIsCutShort_IsStillASuccess(string rest)
    {
        Assert.IsNull(await ExportAsync(new PiecewiseConnection([Ok, rest], AfterTheAnswer.Resets)));
        Assert.IsNull(await ExportAsync(new PiecewiseConnection([Ok, rest], AfterTheAnswer.Closes)));
    }

    [TestMethod]
    public async Task ExportAsync_AChunkSizeThatIsNotHexadecimal_EndsTheReadThere()
    {
        var connection = new PiecewiseConnection([Ok, "Transfer-Encoding: chunked\r\n\r\n", "zz\r\n", "more\r\n"], AfterTheAnswer.Stalls);

        Assert.IsNull(await ExportAsync(connection));

        Assert.AreEqual(Ok.Length + 30 + 4, connection.BytesReadWhenDisposed);
    }

    [TestMethod]
    public async Task ExportAsync_AnAnswerLongerThanTheLimit_IsReadNoFurtherAndKeepsItsOutcome()
    {
        var connection = new PiecewiseConnection([Ok, "\r\n", new string('x', OtlpCollectorAnswerRemainder.MaxLength)], AfterTheAnswer.Stalls);

        Assert.IsNull(await ExportAsync(connection));

        Assert.AreEqual(Ok.Length + OtlpCollectorAnswerRemainder.MaxLength, connection.BytesReadWhenDisposed);
    }

    [TestMethod]
    [Timeout(30000, CooperativeCancellation = true)]
    public async Task ExportAsync_TheRestNeverComes_StopsWaitingAfterFiveSecondsAndKeepsTheOutcome()
    {
        var clock = new ElapsingTimeProvider();
        var connection = new PiecewiseConnection([Ok, "Content-Length: 2\r\n\r\n"], AfterTheAnswer.Stalls);

        Assert.IsNull(await ExportAsync(connection, clock));

        Assert.AreEqual(TimeSpan.FromSeconds(5), clock.DueTime);
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    [Timeout(30000, CooperativeCancellation = true)]
    public async Task ExportAsync_CancelledWhileTheRestIsRead_StopsReadingAndKeepsTheOutcome()
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new PiecewiseConnection([Ok, "Content-Length: 2\r\n\r\n"], AfterTheAnswer.Stalls) { Stalling = cancellation.Cancel };

        Assert.IsNull(await ExportAsync(connection, cancellationToken: cancellation.Token));

        Assert.IsTrue(connection.IsDisposed);
    }

    private static Task<string?> ExportAsync(
        IConnection connection, TimeProvider? clock = null, CancellationToken cancellationToken = default) =>
        new OtlpHttpExporter(new RecordedConnector(ConnectResult.Connected(connection))) { TimeProvider = clock ?? TimeProvider.System }
            .ExportAsync("http://collector/v1/traces", [1], cancellationToken);

    /// <summary>What the collector does once it has sent its answer.</summary>
    public enum AfterTheAnswer
    {
        /// <summary>It closes the connection.</summary>
        Closes,

        /// <summary>It resets the connection.</summary>
        Resets,

        /// <summary>It keeps the connection open and sends nothing.</summary>
        Stalls,
    }

    /// <summary>A fake connection that gives each piece of the answer in reads of its own.</summary>
    private sealed class PiecewiseConnection(string[] pieces, AfterTheAnswer after) : IConnection
    {
        private readonly Queue<byte[]> _pieces = new(pieces.Select(Encoding.Latin1.GetBytes));
        private int _position;
        private int _bytesRead;

        public Action Stalling { get; init; } = () => { };

        public int BytesReadWhenDisposed { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool ReadPastTheAnswer { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_pieces.TryPeek(out var piece))
            {
                var count = Math.Min(buffer.Length, piece.Length - _position);
                piece.AsMemory(_position, count).CopyTo(buffer);
                _position += count;
                _bytesRead += count;
                if (_position == piece.Length)
                {
                    _pieces.Dequeue();
                    _position = 0;
                }

                return count;
            }

            ReadPastTheAnswer = true;
            if (after == AfterTheAnswer.Resets)
            {
                throw new IOException("An existing connection was forcibly closed by the remote host.");
            }

            if (after == AfterTheAnswer.Stalls)
            {
                Stalling();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            BytesReadWhenDisposed = _bytesRead;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>A clock on which every timer's time passes at once.</summary>
    private sealed class ElapsingTimeProvider : TimeProvider
    {
        public TimeSpan DueTime { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            DueTime = dueTime;
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
