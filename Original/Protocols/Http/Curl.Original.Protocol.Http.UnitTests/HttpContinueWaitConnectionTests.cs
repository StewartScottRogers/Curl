using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpContinueWaitConnection" />: the wait for <c>100 Continue</c> curl 8.21.0
/// was measured to make (one second, or the <c>--expect100-timeout</c> value), run on
/// <see cref="FakeTimeProvider" />, and the replay of
/// whatever the wait read. Every early reply is read with 1-byte reads and with one read.
/// </summary>
[TestClass]
public sealed class HttpContinueWaitConnectionTests
{
    private const string Final = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private const string ExpectationFailedReply = "HTTP/1.1 417 Expectation Failed\r\nContent-Length: 0\r\n\r\n";

    private static readonly int[] ChunkSizes = [1, 65536];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void ContinueWait_NotSet_IsTheMeasuredOneSecond()
    {
        Diagnostics.Arrange("--expect100-timeout", "not set");

        TimeSpan wait = new HttpContinueWaitConnection(new ScriptedConnection([], 1)).ContinueWait;

        Diagnostics.Act("continue wait", wait);
        Diagnostics.Assert("continue wait", TimeSpan.FromSeconds(1), wait);
        Assert.AreEqual(TimeSpan.FromSeconds(1), wait);
    }

    [TestMethod]
    [DataRow(200, DisplayName = "--expect100-timeout 0.2")]
    [DataRow(3000, DisplayName = "--expect100-timeout 3")]
    public async Task WaitForContinueAsync_ContinueWaitSet_SendsTheBodyWhenThatWaitHasPassed(int milliseconds)
    {
        // curl 8.21.0 sent a 2,000,000-byte -d body 200 ms and 3 s after the head (BL-624 Notes).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        GatedConnection inner = new(Encoding.Latin1.GetBytes(Final), 65536, 1);
        HttpContinueWaitConnection connection = new(inner) { ContinueWait = TimeSpan.FromMilliseconds(milliseconds) };
        Diagnostics.Arrange("continue wait ms", milliseconds);

        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.TimerCreatedAsync(TimeSpan.FromMilliseconds(milliseconds));
        time.Advance(TimeSpan.FromMilliseconds(milliseconds - 1));
        Diagnostics.Act("completed one millisecond early", wait.IsCompleted);
        Assert.IsFalse(wait.IsCompleted, "The wait ended early.");
        time.Advance(TimeSpan.FromMilliseconds(1));

        bool sends = await wait;
        Diagnostics.Act("sends the body", sends);
        Diagnostics.Assert("wait ran out", true, connection.WaitRanOut);
        Assert.IsTrue(sends);
        Assert.IsTrue(connection.WaitRanOut);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ContinueWaitLongerThanATimerTakes_WaitsWithoutATimer()
    {
        using CancellationTokenSource cancellation = new();
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HttpContinueWaitConnection connection = new(new GatedConnection([], 1, 1))
        {
            ContinueWait = HttpContinueWaitConnection.LongestTimedWait + TimeSpan.FromMilliseconds(1),
        };
        Diagnostics.Arrange("continue wait", connection.ContinueWait);

        Task<bool> wait = connection.WaitForContinueAsync(time, cancellation.Token).AsTask();
        time.Advance(HttpContinueWaitConnection.LongestTimedWait);
        Diagnostics.Act("wait completed", wait.IsCompleted);
        Diagnostics.Assert("timer created", false, time.FirstTimerCreated.IsCompleted);
        Assert.IsFalse(wait.IsCompleted, "The wait ended.");
        Assert.IsFalse(time.FirstTimerCreated.IsCompleted, "A timer was created.");
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await wait);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ContinueWaitTheLongestATimerTakes_WaitsOnATimer()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HttpContinueWaitConnection connection = new(new GatedConnection([], 1, 1)) { ContinueWait = HttpContinueWaitConnection.LongestTimedWait };
        Diagnostics.Arrange("continue wait", connection.ContinueWait);

        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.TimerCreatedAsync(HttpContinueWaitConnection.LongestTimedWait);
        time.Advance(HttpContinueWaitConnection.LongestTimedWait);

        bool sends = await wait;
        Diagnostics.Act("sends the body", sends);
        Diagnostics.Assert("sends the body", true, sends);
        Assert.IsTrue(sends);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_NothingArrives_SendsTheBodyWhenOneSecondHasPassed()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        GatedConnection inner = new(Encoding.Latin1.GetBytes(Final), 65536, 1);
        HttpContinueWaitConnection connection = new(inner);
        Diagnostics.Arrange("response after the wait", Visible(Final));

        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.FirstTimerCreated;
        time.Advance(TimeSpan.FromMilliseconds(999));
        Diagnostics.Act("completed at 999 ms", wait.IsCompleted);
        Assert.IsFalse(wait.IsCompleted, "The wait ended before one second.");
        time.Advance(TimeSpan.FromMilliseconds(1));

        bool sends = await wait;
        Diagnostics.Act("sends the body", sends);
        Assert.IsTrue(sends);
        await connection.WriteAsync("x"u8.ToArray(), CancellationToken.None);
        string read = await ReadAllAsync(connection);
        Diagnostics.Assert("read", Visible(Final), Visible(read));
        Assert.AreEqual(Final, read);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ContinueArrives_TellsTheWaitBeginningWithItsLengthAndEnding()
    {
        List<string> told = [];
        HttpContinueWaitConnection connection = new(Connection("HTTP/1.1 100 Continue\r\n\r\n" + Final, 65536))
        {
            ContinueWait = TimeSpan.FromMilliseconds(250),
            WaitBegins = wait => told.Add($"begins {wait.TotalMilliseconds}"),
            WaitEnds = () => told.Add("ends"),
        };

        bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

        Assert.IsTrue(sends);
        CollectionAssert.AreEqual(new[] { "begins 250", "ends" }, told);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_WaitRunsOut_TellsTheWaitBeginningWithItsLengthAndEndingOnlyWhenItRunsOut()
    {
        List<string> told = [];
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HttpContinueWaitConnection connection = new(new GatedConnection(Encoding.Latin1.GetBytes(Final), 65536, 1))
        {
            WaitBegins = wait => told.Add($"begins {wait.TotalMilliseconds}"),
            WaitEnds = () => told.Add("ends"),
        };

        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.FirstTimerCreated;
        string[] toldWhileWaiting = [.. told];
        time.Advance(connection.ContinueWait);
        bool sends = await wait;

        Assert.IsTrue(sends);
        CollectionAssert.AreEqual(new[] { "begins 1000" }, toldWhileWaiting);
        CollectionAssert.AreEqual(new[] { "begins 1000", "ends" }, told);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_WaitLongerThanATimerTakes_TellsNoBeginningButStillTheEnd()
    {
        using CancellationTokenSource cancellation = new();
        List<string> told = [];
        HttpContinueWaitConnection connection = new(new GatedConnection([], 1, 1))
        {
            ContinueWait = HttpContinueWaitConnection.LongestTimedWait + TimeSpan.FromMilliseconds(1),
            WaitBegins = _ => told.Add("begins"),
            WaitEnds = () => told.Add("ends"),
        };

        Task<bool> wait = connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), cancellation.Token).AsTask();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await wait);
        CollectionAssert.AreEqual(new[] { "ends" }, told);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ContinueArrives_SendsTheBodyAndReplaysIt()
    {
        const string response = "HTTP/1.1 100 Continue\r\n\r\n" + Final;
        Diagnostics.Arrange("response", Visible(response));
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(Connection(response, chunkSize));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);
            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsTrue(sends, $"Chunk size {chunkSize}");
            string read = await ReadAllAsync(connection);
            Diagnostics.Assert($"replayed at chunk size {chunkSize}", Visible(response), Visible(read));
            Assert.AreEqual(response, read, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("HTTP/1.1 401 No\r\nContent-Length: 3\r\n\r\nno!", DisplayName = "Final status")]
    [DataRow("FOO\r\n\r\n", DisplayName = "Not a status line")]
    [DataRow("HTTP/1.1 100 Continue", DisplayName = "Closed before the line feed")]
    [DataRow("", DisplayName = "Closed at once")]
    public async Task WaitForContinueAsync_AnythingElseArrives_LeavesTheBodyUnsentAndReplaysIt(string response)
    {
        Diagnostics.Arrange("response", Visible(response));
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(Connection(response, chunkSize));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);
            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsFalse(sends, $"Chunk size {chunkSize}");
            string read = await ReadAllAsync(connection);
            Diagnostics.Assert($"replayed at chunk size {chunkSize}", Visible(response), Visible(read));
            Assert.AreEqual(response, read, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ReplyStartsWithABareLineFeed_StopsReadingAtItAndLeavesTheBodyUnsent()
    {
        // The read after the reply fails, so a wait that read past the first line feed
        // would fault and the replay would throw at once instead of returning the reply (AF-0180).
        const string response = "\nHTTP/1.1 100 Continue\r\n\r\n";
        IOException failure = new("Reset.");
        Diagnostics.Arrange("response", Visible(response));
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(new ScriptedConnection(Encoding.Latin1.GetBytes(response), chunkSize, null, failure));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);
            byte[] first = new byte[1];
            int read = await connection.ReadAsync(first, CancellationToken.None);

            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Diagnostics.Assert($"first replayed byte at chunk size {chunkSize}", "\\n", Visible(Encoding.Latin1.GetString(first, 0, read)));
            Assert.IsFalse(sends, $"Chunk size {chunkSize}");
            Assert.AreEqual(1, read, $"Chunk size {chunkSize}");
            Assert.AreEqual((byte)'\n', first[0], $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task WaitForContinueAsync_LineLongerThanTheLineLimit_StopsReadingAndLeavesTheBodyUnsent()
    {
        byte[] response = Encoding.ASCII.GetBytes(new string('H', HttpLineReader.MaximumLineLength + 5));
        HttpContinueWaitConnection connection = new(new ScriptedConnection(response, 65536));
        Diagnostics.Arrange("line length", response.Length);

        bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

        Diagnostics.Act("sends the body", sends);
        Assert.IsFalse(sends);
        int replayed = (await ReadAllAsync(connection)).Length;
        Diagnostics.Assert("replayed length", response.Length, replayed);
        Assert.AreEqual(response.Length, replayed);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_ReadFails_LeavesTheBodyUnsentAndTheNextReadThrows()
    {
        IOException failure = new("Reset.");
        HttpContinueWaitConnection connection = new(new ScriptedConnection([], 1, null, failure));
        Diagnostics.Arrange("read failure", failure.Message);

        bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

        Diagnostics.Act("sends the body", sends);
        Assert.IsFalse(sends);
        IOException thrown = await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));
        Diagnostics.Assert("next read throws", failure.Message, thrown.Message);
        Assert.AreSame(failure, thrown);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_Cancelled_Throws()
    {
        using CancellationTokenSource cancellation = new();
        HttpContinueWaitConnection connection = new(new GatedConnection([], 1, 1));
        Diagnostics.Arrange("connection", "gated, nothing arrives");

        Task<bool> wait = connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), cancellation.Token).AsTask();
        await cancellation.CancelAsync();

        OperationCanceledException thrown = await Assert.ThrowsAsync<OperationCanceledException>(async () => await wait);
        Diagnostics.Act("thrown", thrown.GetType().Name);
        Diagnostics.Assert("cancelled", true, wait.IsCanceled || wait.IsFaulted);
    }

    [TestMethod]
    public async Task WaitForContinueAsync_Final2xxOnAMultiplexedStream_HoldsTheBodyUntilTheWaitRunsOut()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HttpContinueWaitConnection connection = new(Connection("HTTP/2 200 \r\n\r\n", 65536)) { IsMultiplexedStream = true };
        Diagnostics.Arrange("response on a stream", "HTTP/2 200");

        bool sendsNow = await connection.WaitForContinueAsync(time, CancellationToken.None);
        bool held = connection.HoldsBody;
        Task sending = connection.SendHeldBodyAsync(CancellationToken.None).AsTask();
        bool sentBeforeTheWaitRanOut = sending.IsCompleted;
        time.Advance(HttpRequestOptions.DefaultContinueWait);
        await sending;

        Diagnostics.Assert("sends the body at once, holds it", "False, True", $"{sendsNow}, {held}");
        Assert.IsFalse(sendsNow);
        Assert.IsTrue(held);
        Assert.IsFalse(sentBeforeTheWaitRanOut);
        Assert.IsFalse(connection.StoppedStreamUpload);
    }

    [TestMethod]
    [DataRow("HTTP/2 100 \r\n\r\n", true, false)]
    [DataRow("HTTP/3 100 \r\n\r\n", true, false)]
    [DataRow("HTTP/2 500 \r\n\r\n", false, true)]
    [DataRow("HTTP/3 500 \r\n\r\n", false, true)]
    public async Task WaitForContinueAsync_StatusOnAMultiplexedStream_IsReadFromTheStreamsStatusLine(string response, bool sends, bool stops)
    {
        HttpContinueWaitConnection connection = new(Connection(response, 65536)) { IsMultiplexedStream = true };
        Diagnostics.Arrange("response on a stream", Visible(response));

        bool sendsNow = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

        Diagnostics.Assert("sends, stops, holds", $"{sends}, {stops}, False", $"{sendsNow}, {connection.StoppedStreamUpload}, {connection.HoldsBody}");
        Assert.AreEqual(sends, sendsNow);
        Assert.AreEqual(stops, connection.StoppedStreamUpload);
        Assert.IsFalse(connection.HoldsBody);
        Assert.IsFalse(connection.StopsSending);
    }

    [TestMethod]
    public async Task SendHeldBodyAsync_AfterA500_SendsOnceTheWaitRunsOutAndNoLongerStopsSending()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        int waitsEnded = 0;
        HttpContinueWaitConnection connection = new(Connection("HTTP/1.1 500 No\r\n\r\n", 65536)) { WaitEnds = () => waitsEnded++ };
        await connection.WaitForContinueAsync(time, CancellationToken.None);
        bool stoppedWhileHeld = connection.StopsSending;
        Diagnostics.Arrange("response", "500 during the wait");

        Task sending = connection.SendHeldBodyAsync(CancellationToken.None).AsTask();
        bool sentBeforeTheWaitRanOut = sending.IsCompleted;
        time.Advance(HttpRequestOptions.DefaultContinueWait);
        await sending;
        connection.Dispose();

        Diagnostics.Assert("stops sending after, waits ended", "False, 1", $"{connection.StopsSending}, {waitsEnded}");
        Assert.IsTrue(stoppedWhileHeld);
        Assert.IsFalse(sentBeforeTheWaitRanOut);
        Assert.IsFalse(connection.StopsSending);
        Assert.IsFalse(connection.HoldsBody);
        Assert.AreEqual(1, waitsEnded);
    }

    [TestMethod]
    public async Task ReadAsync_WithoutAWait_ReadsTheConnection()
    {
        HttpContinueWaitConnection connection = new(Connection(Final, 65536));
        Diagnostics.Arrange("response", Visible(Final));

        string read = await ReadAllAsync(connection);

        Diagnostics.Act("read", Visible(read));
        Diagnostics.Assert("read", Visible(Final), Visible(read));
        Assert.AreEqual(Final, read);
    }

    [TestMethod]
    public async Task Members_PassThroughToTheConnectionButDisposeLeavesItOpen()
    {
        ScriptedConnection inner = new([], 1);
        HttpContinueWaitConnection connection = new(inner);
        Diagnostics.Arrange("written", "ab");

        await connection.WriteAsync("ab"u8.ToArray(), CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        await connection.DisposeAsync();

        Diagnostics.Act("inner written", Encoding.Latin1.GetString(inner.Written));
        Diagnostics.Assert("inner disposed", false, inner.IsDisposed);
        Assert.AreEqual(inner.IsSecure, connection.IsSecure);
        Assert.AreEqual(inner.RemoteEndPoint, connection.RemoteEndPoint);
        Assert.AreEqual("ab", Encoding.Latin1.GetString(inner.Written));
        Assert.IsFalse(inner.IsDisposed);
    }

    [TestMethod]
    public async Task SendUnlessStoppedAsync_417AlreadyArrived_SendsNothing()
    {
        const string failed = ExpectationFailedReply;
        GatedConnection inner = new(Encoding.Latin1.GetBytes(failed), 65536, 1);
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);
        Diagnostics.Arrange("response", Visible(failed));

        bool first = await connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None);
        Diagnostics.Act("first send", first);
        Assert.IsTrue(first);
        Assert.AreEqual(failed, await ReadAllAsync(connection));

        Assert.IsTrue(connection.StopsSending);
        bool second = await connection.SendUnlessStoppedAsync("b"u8.ToArray(), CancellationToken.None);
        Diagnostics.Act("second send", second);
        Diagnostics.Assert("inner written", "a", Encoding.Latin1.GetString(inner.Written));
        Assert.IsFalse(second);
        Assert.AreEqual("a", Encoding.Latin1.GetString(inner.Written));
    }

    [TestMethod]
    [DataRow(ExpectationFailedReply, DisplayName = "417")]
    [DataRow("HTTP/1.1 500 Internal Server Error\r\nContent-Length: 0\r\n\r\n", DisplayName = "500")]
    [DataRow("HTTP/1.1 301 Moved Permanently\r\nLocation: /v\r\nContent-Length: 0\r\n\r\n", DisplayName = "301")]
    [DataRow("HTTP/1.1 300 Multiple Choices\r\nContent-Length: 0\r\n\r\n", DisplayName = "300, the lowest that stops")]
    public async Task SendUnlessStoppedAsync_300OrAboveArrivesDuringTheWrite_CancelsIt(string failed)
    {
        Diagnostics.Arrange("response", Visible(failed));
        foreach (int chunkSize in ChunkSizes)
        {
            GatedConnection inner = new(Encoding.Latin1.GetBytes(failed), chunkSize, 1) { StallsWritesOnceReleased = true };
            HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);

            bool first = await connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None);
            bool second = await connection.SendUnlessStoppedAsync("b"u8.ToArray(), CancellationToken.None);
            Diagnostics.Act($"sends at chunk size {chunkSize}", $"{first}, {second}");
            Diagnostics.Assert($"inner written at chunk size {chunkSize}", "a", Encoding.Latin1.GetString(inner.Written));
            Assert.IsTrue(first, $"Chunk size {chunkSize}");
            Assert.IsFalse(second, $"Chunk size {chunkSize}");
            Assert.AreEqual("a", Encoding.Latin1.GetString(inner.Written), $"Chunk size {chunkSize}");
            Assert.AreEqual(failed, await ReadAllAsync(connection), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n", DisplayName = "100 Continue after the wait")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", DisplayName = "200")]
    [DataRow("HTTP/1.1 299 Odd\r\nContent-Length: 0\r\n\r\n", DisplayName = "299, the highest that does not stop")]
    public async Task SendUnlessStoppedAsync_Below300_LetsTheWriteFinish(string response)
    {
        GatedConnection inner = new(Encoding.Latin1.GetBytes(response), 65536, 1);
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);
        Diagnostics.Arrange("response", Visible(response));

        bool first = await connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None);
        Assert.IsTrue(first);
        Assert.AreEqual(response, await ReadAllAsync(connection));
        bool second = await connection.SendUnlessStoppedAsync("b"u8.ToArray(), CancellationToken.None);
        Diagnostics.Act("sends", $"{first}, {second}");
        Assert.IsTrue(second);

        Diagnostics.Assert("inner written", "ab", Encoding.Latin1.GetString(inner.Written));
        Assert.IsFalse(connection.StopsSending);
        Assert.AreEqual("ab", Encoding.Latin1.GetString(inner.Written));
    }

    [TestMethod]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n", DisplayName = "100 Continue after the wait")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", DisplayName = "200")]
    [DataRow("HTTP/1.1 299 Odd\r\nContent-Length: 0\r\n\r\n", DisplayName = "299, the highest that does not stop")]
    public async Task SendUnlessStoppedAsync_Below300ArrivesDuringTheWrite_LetsItFinish(string response)
    {
        HeldWriteConnection inner = new(Encoding.Latin1.GetBytes(response));
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);
        Diagnostics.Arrange("response", Visible(response));

        Task<bool> send = connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None).AsTask();
        Assert.IsFalse(send.IsCompleted);
        inner.DeliverResponse();
        bool cancellationRequested = inner.WriteCancellationRequested;
        inner.FinishWrites();
        bool sent = await send;
        Diagnostics.Act("send", sent);

        // Checked before the write finishes: a cancellation requested with CancelAsync reaches
        // the write on another thread, so WriteCancelled alone can miss it (AF-0115, BL-1959).
        Diagnostics.Assert("write cancellation requested", false, cancellationRequested);
        Assert.IsFalse(cancellationRequested);

        Diagnostics.Assert("write cancelled", false, inner.WriteCancelled);
        Assert.IsFalse(inner.WriteCancelled);
        Assert.IsTrue(sent);
        Assert.IsFalse(connection.StopsSending);
        Assert.AreEqual("a", Encoding.Latin1.GetString(inner.Written));
        Assert.AreEqual(response, await ReadAllAsync(connection));
    }

    // Measured with curl 8.24.0 over TLS: an alert, a bad record and close_notify each end an upload the server has stopped
    // reading, and the read of the response says why (BL-7325).
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SendUnlessStoppedAsync_ConnectionEndsUnansweredDuringTheWrite_CancelsItAndSendsNoMore(bool tlsFails)
    {
        MissingCloseNotifyException? alert = tlsFails ? new("the server's alert") : null;
        HeldWriteConnection inner = new([]) { ReadFailure = alert };
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);

        Task<bool> send = connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None).AsTask();
        Assert.IsFalse(send.IsCompleted);
        inner.DeliverResponse();
        bool sent = await send.WaitAsync(TimeSpan.FromSeconds(10));
        bool sentMore = await connection.SendUnlessStoppedAsync("b"u8.ToArray(), CancellationToken.None);

        Diagnostics.Act("sends", $"{sent}, {sentMore}");
        Assert.IsFalse(sent);
        Assert.IsFalse(sentMore);
        Assert.IsTrue(inner.WriteCancelled);
        Assert.IsEmpty(inner.Written);
        if (tlsFails)
        {
            Assert.AreSame(alert, await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None)));
        }
        else
        {
            Assert.AreEqual(0, await connection.ReadAsync(new byte[1], CancellationToken.None));
        }
    }

    // A reset fails the write itself, which reports it.
    [TestMethod]
    public async Task SendUnlessStoppedAsync_ReadFailsWithoutTlsDuringTheWrite_LetsTheWriteFinish()
    {
        HeldWriteConnection inner = new([]) { ReadFailure = new IOException("reset") };
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);

        Task<bool> send = connection.SendUnlessStoppedAsync("a"u8.ToArray(), CancellationToken.None).AsTask();
        inner.DeliverResponse();
        inner.FinishWrites();

        Assert.IsTrue(await send.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.IsFalse(inner.WriteCancelled);
    }

    [TestMethod]
    public async Task SendUnlessStoppedAsync_Cancelled_Throws()
    {
        GatedConnection inner = new(Encoding.Latin1.GetBytes(Final), 65536, 1) { StallsWritesOnceReleased = true };
        HttpContinueWaitConnection connection = await PastTheWaitAsync(inner);
        await inner.WriteAsync("a"u8.ToArray(), CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        Diagnostics.Arrange("connection", "writes stall once released");

        Task<bool> send = connection.SendUnlessStoppedAsync("b"u8.ToArray(), cancellation.Token).AsTask();
        await cancellation.CancelAsync();

        OperationCanceledException thrown = await Assert.ThrowsAsync<OperationCanceledException>(() => send);
        Diagnostics.Act("thrown", thrown.GetType().Name);
        Diagnostics.Assert("send completed", true, send.IsCompleted);
    }

    /// <summary>
    /// Wraps <paramref name="inner" /> and lets its wait for <c>100 Continue</c> run out.
    /// </summary>
    private static async Task<HttpContinueWaitConnection> PastTheWaitAsync(IConnection inner)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        HttpContinueWaitConnection connection = new(inner);
        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.FirstTimerCreated;
        time.Advance(connection.ContinueWait);
        Assert.IsTrue(await wait);
        return connection;
    }

    private static ScriptedConnection Connection(string response, int chunkSize) =>
        new(Encoding.Latin1.GetBytes(response), chunkSize);

    private static async Task<string> ReadAllAsync(HttpContinueWaitConnection connection)
    {
        MemoryStream all = new();
        byte[] buffer = new byte[7];
        int read;
        while ((read = await connection.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            all.Write(buffer, 0, read);
        }

        return Encoding.Latin1.GetString(all.ToArray());
    }

    private static string Visible(string text) => text.Replace("\r", "\\r").Replace("\n", "\\n");
}
