using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// <c>-m</c>, <c>--connect-timeout</c> and failed sends and receives, measured on curl 8.21.0
/// against a loopback server (BL-174 Notes).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ContentLengthHead = "HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\n";

    [TestMethod]
    [DataRow("", "0 bytes received")]
    [DataRow(ContentLengthHead, "0 out of 100 bytes received")]
    [DataRow(ContentLengthHead + "hello", "5 out of 100 bytes received")]
    [DataRow("HTTP/1.1 200 OK\r\n\r\nhello", "5 bytes received")]
    [DataRow("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n", "5 bytes received")]
    public async Task ExecuteAsync_ServerStallsPastMaxTime_FailsWithExit28AndTheMeasuredMessage(string response, string received)
    {
        // curl -m 1 against a server that sent this and stalled:
        // curl: (28) Operation timed out after 1008 milliseconds with 5 out of 100 bytes received.
        foreach (int chunkSize in ChunkSizes)
        {
            FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
            StalledConnection connection = new(Encoding.Latin1.GetBytes(response), chunkSize);
            MemoryStream output = new();
            TransferContext context = new()
            {
                Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
                Output = output,
                TimeProvider = time,
                MaxTime = TimeSpan.FromSeconds(1),
            };
            Diagnostics.Arrange("chunk size", chunkSize);
            Diagnostics.Arrange("scripted response before the stall", OneLine(response));
            Diagnostics.Arrange("max time", "1000 ms");

            Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
            await connection.Stalled;
            time.Advance(TimeSpan.FromMilliseconds(999));
            Diagnostics.Assert("completed after 999 ms", false, transfer.IsCompleted);
            Assert.IsFalse(transfer.IsCompleted, $"Chunk size {chunkSize}: ended before -m passed.");
            time.Advance(TimeSpan.FromMilliseconds(1));
            TransferResult result = await transfer;

            WriteResult(result);
            Diagnostics.Act("bytes transferred", result.BytesTransferred);
            Diagnostics.Assert("error text", "Operation timed out after 1000 milliseconds with " + received, result.ErrorMessage);
            Diagnostics.Assert("bytes transferred", output.Length, result.BytesTransferred);
            Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual("Operation timed out after 1000 milliseconds with " + received, result.ErrorMessage, $"Chunk size {chunkSize}");
            Assert.AreEqual(output.Length, result.BytesTransferred, $"Chunk size {chunkSize}");
            Assert.IsNotNull(result.Report, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledAtTheSameInstantMaxTimePasses_KeepsItsOwnMeasuredMessage()
    {
        // The runner's -m watchdog cancels the transfer's token at the instant -m passes; its
        // timer, created first, fires first (ADR-0117, Decision 4).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using CancellationTokenSource runnerWatchdog = new(TimeSpan.FromSeconds(1), time);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            CancellationToken = runnerWatchdog.Token,
        };
        Diagnostics.Arrange("scripted response before the stall", "200, Content-Length: 100, body hello");
        Diagnostics.Arrange("max time and watchdog", "1000 ms each");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Assert("error text", "Operation timed out after 1000 milliseconds with 5 out of 100 bytes received", result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Operation timed out after 1000 milliseconds with 5 out of 100 bytes received", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledBeforeMaxTimePasses_LetsTheCancellationOut()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using CancellationTokenSource transferCancellation = new();
        StalledConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            CancellationToken = transferCancellation.Token,
        };
        Diagnostics.Arrange("scripted response before the stall", "200, Content-Length: 100, body hello");
        Diagnostics.Arrange("max time", "1000 ms, cancelled before it passes");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        await transferCancellation.CancelAsync();

        Diagnostics.Act("transfer cancelled", transferCancellation.IsCancellationRequested);
        Diagnostics.Assert("exception", nameof(OperationCanceledException), "awaited below");
        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledMidBody_CarriesTheReportAsFarAsItGotOnTheCancellation_BL5862()
    {
        // The -Y/-y watchdog cancels the transfer's token; the engine ends the transfer, so -w still needs the head's timings and lines.
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using CancellationTokenSource transferCancellation = new();
        StalledConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            CancellationToken = transferCancellation.Token,
        };

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        await transferCancellation.CancelAsync();

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);
        TransferReport report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.AreEqual(200, report.ResponseCode);
        // curl 8.24.0 -Y: "* Operation too slow. ..." then this line (STD-578).
        Assert.AreEqual("closing connection #0", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
    }
    [TestMethod]
    public async Task ExecuteAsync_ServerStallsPastMaxTime_ClosesTheConnectionRatherThanLeavingItIntact()
    {
        // AF-0234: a connection abandoned mid-response by -m is closed, never kept for the next
        // URL of the run, which would read the rest of the old response as its own.
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536);
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            Events = events,
        };
        Diagnostics.Arrange("scripted response before the stall", "200, Content-Length: 100, body hello");
        Diagnostics.Arrange("max time", "1000 ms");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.IsFalse(events.Info.Any(line => line.EndsWith(" left intact", StringComparison.Ordinal)), string.Join("\n", events.Info));
        Assert.StartsWith("closing connection #", events.Info.Last(line => line.Contains("connection #", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerStallsPastMaxTime_ReportsTheHeadAndTheBodyWritten()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), 65536);
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = output,
            TimeProvider = time,
            MaxTime = TimeSpan.FromMilliseconds(2500),
        };
        Diagnostics.Arrange("scripted response before the stall", "200, Content-Length: 100, body hello");
        Diagnostics.Arrange("max time", "2500 ms");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromMilliseconds(2500));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Act("report", $"response code {result.Report?.ResponseCode}, download size {result.Report?.DownloadSize}");
        Diagnostics.Assert("body", "hello", Latin1(output.ToArray()));
        Assert.AreEqual("Operation timed out after 2500 milliseconds with 5 out of 100 bytes received", result.ErrorMessage);
        Assert.AreEqual("hello", Latin1(output.ToArray()));
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.AreEqual(5L, result.Report.DownloadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_OperationStartedEarlier_CountsMaxTimeAndTheMessageFromTheOperationStart()
    {
        // curl -sS -L -m 2 against a first hop that answers 302 after 1.5 s and a second hop
        // that never answers: curl: (28) Operation timed out after 2006 milliseconds with 0
        // bytes received (BL-299 Notes).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        long operationStarted = time.GetTimestamp();
        time.Advance(TimeSpan.FromMilliseconds(1500));
        StalledConnection connection = new([], 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18299/b"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(2),
            OperationStarted = operationStarted,
        };
        Diagnostics.Arrange("max time", "2000 ms, operation started 1500 ms earlier");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromMilliseconds(499));
        Diagnostics.Assert("completed after 1999 ms", false, transfer.IsCompleted);
        Assert.IsFalse(transfer.IsCompleted, "Ended before -m passed since the operation started.");
        time.Advance(TimeSpan.FromMilliseconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Assert("error text", "Operation timed out after 2000 milliseconds with 0 bytes received", result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Operation timed out after 2000 milliseconds with 0 bytes received", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeSpentBeforeTheCall_EndsTheConnectAtOnceCountingFromTheCall()
    {
        // curl counts the connect message from the start of this request (t_startsingle).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        long operationStarted = time.GetTimestamp();
        time.Advance(TimeSpan.FromSeconds(3));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://10.255.255.1/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(2),
            OperationStarted = operationStarted,
        };
        Diagnostics.Arrange("max time", "2000 ms, operation started 3000 ms earlier, connect never completes");

        TransferResult result = await new HttpProtocolHandler(new StalledConnector(), new SilentAuthenticator()).ExecuteAsync(context);

        WriteResult(result);
        Diagnostics.Assert("error text", "Connection timed out after 0 milliseconds", result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 0 milliseconds", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeZero_SetsNoLimitAndCancellationStillEndsTheTransfer()
    {
        // curl -m 0 sets no limit.
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new([], 65536);
        using CancellationTokenSource cancellation = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.Zero,
            CancellationToken = cancellation.Token,
        };
        Diagnostics.Arrange("max time", "0 (no limit), server stalls");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        time.Advance(TimeSpan.FromDays(1));
        Diagnostics.Assert("completed after a day", false, transfer.IsCompleted);
        Assert.IsFalse(transfer.IsCompleted, "-m 0 ended the transfer.");
        await cancellation.CancelAsync();
        Diagnostics.Act("transfer cancelled", cancellation.IsCancellationRequested);

        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileMaxTimeRuns_Throws()
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new([], 65536);
        using CancellationTokenSource cancellation = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18174/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            MaxTime = TimeSpan.FromSeconds(1),
            CancellationToken = cancellation.Token,
        };
        Diagnostics.Arrange("max time", "1000 ms, server stalls, cancelled before it passes");

        Task<TransferResult> transfer = Handler(QueueConnector.For(connection)).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        await cancellation.CancelAsync();

        Diagnostics.Act("transfer cancelled", cancellation.IsCancellationRequested);
        Diagnostics.Assert("exception", nameof(OperationCanceledException), "awaited below");
        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);
    }

    [TestMethod]
    [DataRow(1000, null, 1000, "Connection timeout after 1000 ms")]
    [DataRow(null, 500, 500, "Connection timed out after 500 milliseconds")]
    [DataRow(3000, 2000, 2000, "Connection timed out after 2000 milliseconds")]
    [DataRow(null, null, 300000, "Connection timeout after 300000 ms")]
    [DataRow(0, null, 300000, "Connection timeout after 300000 ms")]
    public async Task ExecuteAsync_ConnectNeverCompletes_FailsWithExit28AtTheFirstLimit(int? connectTimeout, int? maxTime, int limit, string expectedMessage)
    {
        // curl --connect-timeout 1 http://10.255.255.1/: curl: (28) Connection timeout after 1020 ms (8.24.0, BL-6808).
        // curl -m 1 http://10.255.255.1/: curl: (28) Connection timed out after 1007 milliseconds.
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnector connector = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://10.255.255.1/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            ConnectTimeout = connectTimeout is { } connect ? TimeSpan.FromMilliseconds(connect) : null,
            MaxTime = maxTime is { } max ? TimeSpan.FromMilliseconds(max) : null,
        };
        Diagnostics.Arrange("connect timeout ms", connectTimeout?.ToString(CultureInfo.InvariantCulture) ?? "(none)");
        Diagnostics.Arrange("max time ms", maxTime?.ToString(CultureInfo.InvariantCulture) ?? "(none)");
        Diagnostics.Arrange("expected limit ms", limit);

        Task<TransferResult> transfer = new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(context).AsTask();
        await connector.Started;
        time.Advance(TimeSpan.FromMilliseconds(limit - 1));
        Diagnostics.Assert("completed one ms before the limit", false, transfer.IsCompleted);
        Assert.IsFalse(transfer.IsCompleted, "The connect ended before its limit.");
        time.Advance(TimeSpan.FromMilliseconds(1));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Assert("error text", expectedMessage, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(expectedMessage, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(1000, null, 1000)]
    [DataRow(3000, 2000, 2000)]
    public async Task ExecuteAsync_HandshakeOutlastsTheLimit_FailsWithExit28AndTheTimedOutAfterMillisecondsText(int connectTimeout, int? maxTime, int limit)
    {
        // curl 8.24.0 (Schannel) --connect-timeout 1 https://127.0.0.1:<port>/ against a server that accepts and never
        // answers the ClientHello: curl: (28) Connection timed out after 1008 milliseconds (multi.c, BL-6861).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnector connector = new() { StallsInHandshake = true };
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("https://127.0.0.1:18861/"),
            Output = new MemoryStream(),
            TimeProvider = time,
            ConnectTimeout = TimeSpan.FromMilliseconds(connectTimeout),
            MaxTime = maxTime is { } max ? TimeSpan.FromMilliseconds(max) : null,
        };
        string expected = $"Connection timed out after {limit} milliseconds";
        Diagnostics.Arrange("connect timeout ms", connectTimeout);
        Diagnostics.Arrange("expected limit ms", limit);

        Task<TransferResult> transfer = new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(context).AsTask();
        await connector.Started;
        time.Advance(TimeSpan.FromMilliseconds(limit));
        TransferResult result = await transfer;

        WriteResult(result);
        Diagnostics.Assert("error text", expected, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileConnecting_Throws()
    {
        StalledConnector connector = new();
        using CancellationTokenSource cancellation = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://10.255.255.1/"),
            Output = new MemoryStream(),
            TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
            CancellationToken = cancellation.Token,
        };
        Diagnostics.Arrange("connect", "never completes, cancelled while connecting");

        Task<TransferResult> transfer = new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(context).AsTask();
        await connector.Started;
        await cancellation.CancelAsync();

        Diagnostics.Act("transfer cancelled", cancellation.IsCancellationRequested);
        Diagnostics.Assert("exception", nameof(OperationCanceledException), "awaited below");
        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow(0, SocketError.ConnectionReset, "Send failure: Connection was reset")]
    [DataRow(1, SocketError.ConnectionReset, "Send failure: Connection was reset")]
    [DataRow(null, SocketError.ConnectionReset, "Send failure: Connection was reset")]
    [DataRow(0, SocketError.ConnectionAborted, "Send failure: Connection was aborted")]
    [DataRow(1, SocketError.ConnectionAborted, "Send failure: Connection was aborted")]
    public async Task ExecuteAsync_SocketErrorFailsASend_FailsWithExit55AndTheWinsockWords(int? writesBeforeFailure, SocketError socketError, string message)
    {
        // A server that answered and reset while curl still sent a 50 MB body:
        // curl: (55) Send failure: Connection was reset (lib/cf-socket.c line 1562).
        await AssertSendFailsAsync(writesBeforeFailure, new IOException("Reset.", new SocketException((int)socketError)), message);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow(0, SocketError.ConnectionReset)]
    [DataRow(1, SocketError.ConnectionReset)]
    [DataRow(null, SocketError.ConnectionReset)]
    [DataRow(0, SocketError.ConnectionAborted)]
    [DataRow(1, SocketError.ConnectionAborted)]
    public async Task ExecuteAsync_SocketErrorFailsASend_FailsWithExit55AndTheSocketErrorsOwnWords(int? writesBeforeFailure, SocketError socketError)
    {
        SocketException failure = new((int)socketError);

        await AssertSendFailsAsync(writesBeforeFailure, new IOException("Reset.", failure), "Send failure: " + failure.Message);
    }

    [TestMethod]
    public async Task ExecuteAsync_SendFailsWithNoSocketError_FailsWithExit55AndCurlsGenericText()
    {
        // The text is curl_easy_strerror(55).
        await AssertSendFailsAsync(0, new IOException("Broken."), "Failed sending data to the peer");
    }

    private async Task AssertSendFailsAsync(int? writesBeforeFailure, IOException failure, string message)
    {
        // The body outgrows the upload buffer the head shares, so it takes a second write (BL-1215).
        FailingSendConnection connection = new(failure, writesBeforeFailure);
        HttpRequestOptions options = new() { Body = new BytesBody(new byte[HttpRequestBodyWriter.UploadBufferSize], "a/b") };
        Diagnostics.Arrange("writes before the failure", writesBeforeFailure?.ToString(CultureInfo.InvariantCulture) ?? "(never fails)");
        Diagnostics.Arrange("request body bytes", HttpRequestBodyWriter.UploadBufferSize);

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(BodyContext("http://127.0.0.1:18174/", options));

        // The error text holds the operating system's socket error words, so only whether it matched is written.
        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Assert("error text matches", true, message == result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.IsNotNull(result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_DeferredTlsHandshakeFailsOnTheFirstWrite_FailsWithTheHandshakesExitCode()
    {
        // --tls-earlydata defers the handshake to the request's write (BL-1105); its failure is the connect's.
        FailingSendConnection connection = new(new DeferredTlsHandshakeFailedException(CurlExitCode.SslConnectError, "TLS connect error"), 0);
        Diagnostics.Arrange("first write", "throws deferred TLS handshake failure, SslConnectError");

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(BodyContext("https://127.0.0.1:18174/", new HttpRequestOptions()));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error", result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow(SocketError.ConnectionReset, "Recv failure: Connection was reset")]
    [DataRow(SocketError.ConnectionAborted, "Recv failure: Connection was aborted")]
    public async Task ExecuteAsync_SocketErrorFailsAReceive_FailsWithExit56AndTheWinsockWords(SocketError socketError, string message)
    {
        // A server that reset the connection after reading the request: curl: (56) Recv failure: Connection was reset.
        await AssertReceiveFailsAsync(() => new IOException("Reset.", new SocketException((int)socketError)), message);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow(SocketError.ConnectionReset)]
    [DataRow(SocketError.ConnectionAborted)]
    public async Task ExecuteAsync_SocketErrorFailsAReceive_FailsWithExit56AndTheSocketErrorsOwnWords(SocketError socketError)
    {
        string words = new SocketException((int)socketError).Message;

        await AssertReceiveFailsAsync(() => new IOException("Reset.", new SocketException((int)socketError)), "Recv failure: " + words);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReceiveFailsWithNoSocketError_FailsWithExit56AndCurlsGenericText()
    {
        await AssertReceiveFailsAsync(() => new IOException("Broken."), "Failure when receiving data from the peer");
    }

    private async Task AssertReceiveFailsAsync(Func<IOException> newFailure, string message)
    {
        foreach (int chunkSize in ChunkSizes)
        {
            IOException failure = newFailure();
            ScriptedConnection connection = new(Encoding.Latin1.GetBytes(ContentLengthHead + "hello"), chunkSize, null, failure);
            MemoryStream output = new();
            Diagnostics.Arrange("chunk size", chunkSize);
            Diagnostics.Arrange("scripted response", "200, Content-Length: 100, body hello, then the read fails");

            TransferResult result = await Handler(QueueConnector.For(connection))
                .ExecuteAsync(Context("http://example.com/", output));

            // The error text holds the operating system's socket error words, so only whether it matched is written.
            Diagnostics.Act("exit code", result.ExitCode);
            Diagnostics.Assert("error text matches", true, message == result.ErrorMessage);
            Diagnostics.Assert("body", "hello", Latin1(output.ToArray()));
            Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(message, result.ErrorMessage, $"Chunk size {chunkSize}");
            Assert.AreEqual("hello", Latin1(output.ToArray()), $"Chunk size {chunkSize}");
        }
    }
}
