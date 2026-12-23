using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>
/// Drives the handler through a scripted server, checking each flow against the NATS client protocol
/// ("INFO", "CONNECT", "PUB", "SUB", "UNSUB", "MSG", "PING/PONG", "+OK/ERR").
/// </summary>
[TestClass]
public sealed class NatsProtocolHandlerTests
{
    private const string Info = "INFO {\"server_id\":\"x\",\"max_payload\":8}\r\n";

    private const string Connect = "CONNECT {\"verbose\":false,\"pedantic\":false,\"tls_required\":false,\"name\":\"curl\",\"lang\":\"curl\",\"version\":\"1.0.0\",\"protocol\":1}\r\n";

    [TestMethod]
    public async Task ExecuteAsync_WithData_PublishesAndEndsOnThePong()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "+OK\r\nINFO {}\r\n", "PONG\r\n", "MSG never 1 0\r\n\r\n");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/orders.new", output, "hello");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0, output.Length);
        Assert.AreEqual(Connect + "PUB orders.new 5\r\nhello\r\nPING\r\n", connection.Sent);
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutData_SubscribesAnswersPingsAndWritesEachPayloadUntilClosed()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\nMSG a.b 1 2\r\nhi\r\n", "ping\r\n", "MSG a.b 1 _INBOX.r 3\r\nyo!\r\n");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/a.b", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hi\nyo!\n", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(7, result.BytesTransferred);
        Assert.AreEqual(Connect + "SUB a.b 1\r\nPING\r\nPONG\r\n", connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ACount_UnsubscribesAfterThatManyAndEndsThere()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "MSG a 1 1\r\nx\r\nMSG a 1 1\r\ny\r\nMSG a 1 1\r\nz\r\n");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/a?count=2", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("x\ny\n", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(Connect + "SUB a 1\r\nPING\r\n", connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARequest_SubscribesAnInboxPublishesWithItAndWritesTheReply()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\n", "MSG _INBOX.t 1 4\r\npong\r\n");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/svc.echo?request", output, "ping");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("pong", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(Connect.Replace("\"protocol\":1", "\"protocol\":1,\"headers\":true,\"no_responders\":true") + "SUB _INBOX.t 1\r\nPUB svc.echo _INBOX.t 4\r\nping\r\nPING\r\n", connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARequestWithoutData_PublishesAnEmptyPayload()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "MSG _INBOX.t 1 0\r\n\r\n");

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/svc?count=3&request", new MemoryStream());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.Contains(connection.Sent, "PUB svc _INBOX.t 0\r\n\r\n");
    }

    [TestMethod]
    [DataRow("nats://example.com/svc?request", "x")]
    [DataRow("nats://example.com/svc", "x")]
    public async Task ExecuteAsync_ClosedBeforeTheReply_FailsWithExit52(string url, string data)
    {
        TransferResult result = await ExecuteAsync(ScriptedConnection.Of(Info, "+OK\r\n"), url, new MemoryStream(), data);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(NatsMessages.ClosedBeforeReply, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("-ERR 'Authorization Violation'", CurlExitCode.LoginDenied, "NATS server refused the login: Authorization Violation")]
    [DataRow("-ERR 'Permissions Violation for Publish to a'", CurlExitCode.WeirdServerReply, "NATS server error: Permissions Violation for Publish to a")]
    [DataRow("HELLO there", CurlExitCode.WeirdServerReply, "NATS server sent an unexpected line: HELLO there")]
    [DataRow("-ERR 'bad\u001b[2J'", CurlExitCode.WeirdServerReply, "NATS server error: bad\\x1B[2J")]
    public async Task ExecuteAsync_AnErrorOrUnknownLine_FailsWithItsExitCode(string line, CurlExitCode exitCode, string message)
    {
        TransferResult result = await ExecuteAsync(ScriptedConnection.Of(Info, line + "\r\n"), "nats://al:pw@example.com/a", new MemoryStream(), "x");

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataOfExactlyMaxPayload_PublishesIt()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\n");

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/a", new MemoryStream(), "12345678");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Connect + "PUB a 8\r\n12345678\r\nPING\r\n", connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_DataOverMaxPayload_FailsWithExit63BeforePublishing()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info);

        TransferResult result = await ExecuteAsync(connection, "nats://example.com/a", new MemoryStream(), "123456789");

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual("NATS payload of 9 bytes is larger than the server's max_payload of 8", result.ErrorMessage);
        Assert.AreEqual(string.Empty, connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_PlainUrlToAServerRequiringTls_FailsWithExit35()
    {
        TransferResult result = await ExecuteAsync(ScriptedConnection.Of("INFO {\"tls_required\":true}\r\n"), "nats://example.com/a", new MemoryStream());

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(NatsMessages.TlsRequired, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TlsUrlToAServerRequiringTls_ConnectsWithTlsRequiredAndTheCredentials()
    {
        ScriptedConnection connection = ScriptedConnection.Of("INFO {\"tls_required\":true}\r\n", "PONG\r\n");
        NatsProtocolHandler handler = new(new ScriptedConnector(ConnectResult.Connected(connection)), () => "_INBOX.t");

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("natss://example.com/a"), Output = new MemoryStream(), PostData = "x"u8.ToArray(), Credentials = new NetworkCredential("s3cr3t", string.Empty) });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.StartsWith(connection.Sent, "CONNECT {\"verbose\":false,\"pedantic\":false,\"tls_required\":true,\"name\":\"curl\",\"lang\":\"curl\",\"version\":\"1.0.0\",\"protocol\":1,\"auth_token\":\"s3cr3t\"}\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_ClosedBeforeInfo_FailsWithExit8()
    {
        TransferResult result = await ExecuteAsync(ScriptedConnection.Of(), "nats://example.com/a", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(NatsMessages.NoInfo, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("nats://example.com/a?count=0")]
    [DataRow("nats://example.com/a?count=x")]
    [DataRow("nats://example.com/a?queue=q")]
    public async Task ExecuteAsync_AQueryFieldItDoesNotKnow_FailsWithExit3BeforeConnecting(string url)
    {
        ScriptedConnector connector = new(ConnectResult.Connected(ScriptedConnection.Of()));

        TransferResult result = await new NatsProtocolHandler(connector, () => "_INBOX.t").ExecuteAsync(Context(url, new MemoryStream()));

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        StringAssert.EndsWith(result.ErrorMessage, "\" is neither request nor count=N");
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    [DataRow("nats://example.com/orders.*", "hi", "orders.*")]
    [DataRow("nats://example.com/orders.%3E?request", null, "orders.>")]
    public async Task ExecuteAsync_PublishOrRequestToAWildcard_FailsWithExit3BeforeConnecting(string url, string? data, string subject)
    {
        ScriptedConnector connector = new(ConnectResult.Connected(ScriptedConnection.Of()));
        TransferContext context = Context(url, new MemoryStream(), data);

        TransferResult result = await new NatsProtocolHandler(connector, () => "_INBOX.t").ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual($"NATS subject \"{subject}\" holds a wildcard, which a publish cannot name", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionRefused_GivesTheConnectorsFailure()
    {
        TransferResult result = await new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Refused("Failed to connect")), () => "_INBOX.t").ExecuteAsync(Context("nats://example.com/a", new MemoryStream()));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsConnectionRefused);
    }

    [TestMethod]
    [DataRow("nats://example.com/a", 4222, false)]
    [DataRow("NATSS://example.com/a", 4222, true)]
    [DataRow("natss://example.com:4443/a", 4443, true)]
    [DataRow("nats://example.com:0/a", 0, false)]
    public async Task ExecuteAsync_TheScheme_ChoosesTheDefaultPortAndTls(string url, int port, bool useTls)
    {
        ScriptedConnector connector = new(ConnectResult.Refused("x"));

        await new NatsProtocolHandler(connector, () => "_INBOX.t").ExecuteAsync(Context(url, new MemoryStream()));

        Assert.AreEqual(new ConnectTarget("example.com", port, useTls), connector.Target! with { Events = NoTransferEvents.Instance, DiagnosticLog = NoDiagnosticLog.Instance });
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutAContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Refused("x")), () => "_INBOX.t").ExecuteAsync(null!));

    [TestMethod]
    public void SupportedSchemes_AreNatsAndNatss() =>
        CollectionAssert.AreEqual(new[] { "nats", "natss" }, new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Refused("x")), () => "_INBOX.t").SupportedSchemes.ToArray());

    [TestMethod]
    public void NewInbox_IsInboxPrefixedAndFresh()
    {
        string first = NatsProtocolHandler.NewInbox();

        Assert.MatchesRegex("^_INBOX\\.[0-9a-f]{32}$", first);
        Assert.AreNotEqual(first, NatsProtocolHandler.NewInbox());
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeoutAfterAMessage_ReportsTheBytesWrittenSoFar()
    {
        RecordingProgress progress = new();
        using CancellationTokenSource cancellation = new();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(200));
        MemoryStream output = new();
        NatsProtocolHandler handler = new(new ScriptedConnector(ConnectResult.Connected(new SilentAfter(ScriptedConnection.Of(Info, "MSG x 1 2\r\nok\r\n")))), () => "_INBOX.t");

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("nats://example.com/x"), Output = output, Progress = progress, CancellationToken = cancellation.Token }));

        Assert.AreEqual("ok\n", Encoding.UTF8.GetString(output.ToArray()));
        CollectionAssert.AreEqual(new long[] { 2, 3 }, progress.Downloaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeoutBeforeAnyMessage_ReportsNoBytes()
    {
        RecordingProgress progress = new();
        using CancellationTokenSource cancellation = new();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(200));
        NatsProtocolHandler handler = new(new ScriptedConnector(ConnectResult.Connected(new SilentAfter(ScriptedConnection.Of(Info)))), () => "_INBOX.t");

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("nats://example.com/x"), Output = new MemoryStream(), Progress = progress, CancellationToken = cancellation.Token }));

        Assert.AreEqual(0, progress.Downloaded.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_NormalEndAfterOneMessage_ReportsTheSizeTransferred()
    {
        TransferResult result = await ExecuteAsync(ScriptedConnection.Of(Info, "MSG x 1 2\r\nok\r\n"), "nats://example.com/x?count=1", new MemoryStream());

        Assert.AreEqual(3, result.BytesTransferred);
    }

    private sealed class SilentAfter(ScriptedConnection inner) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int read = await inner.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return read;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public List<long> Downloaded { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add(bytesSoFar);

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedConnection connection, string url, Stream output, string? data = null) =>
        new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), () => "_INBOX.t").ExecuteAsync(Context(url, output, data));

    private static TransferContext Context(string url, Stream output, string? data = null) =>
        new() { Url = CurlUrl.Parse(url), Output = output, PostData = data is null ? null : (ReadOnlyMemory<byte>?)Encoding.UTF8.GetBytes(data) };

    [TestMethod]
    public async Task ExecuteAsync_TheConnectionIsReset_FailsWithExit56()
    {
        TransferResult result = await new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(new ResettingConnection())), () => "_INBOX.t").ExecuteAsync(Context("nats://example.com/a", new MemoryStream()));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }

    private sealed class ResettingConnection : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new IOException("An existing connection was forcibly closed by the remote host.");

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [TestMethod]
    public async Task ExecuteAsync_SubscribedMessages_AreDeclaredUnrepeatableSoRetryKeepsThem_Ext235()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\nMSG a.b 1 2\r\nhi\r\n");
        DeclaredOutputStream output = new();

        await ExecuteAsync(connection, "nats://example.com/a.b", output);

        Assert.AreEqual("hi\n", output.Declared);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARequestsReply_IsNotDeclaredSinceARepeatAsksAgain_Ext235()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\n", "MSG _INBOX.t 1 4\r\npong\r\n");
        DeclaredOutputStream output = new();

        await ExecuteAsync(connection, "nats://example.com/svc.echo?request", output, "ping");

        Assert.AreEqual(4, output.Length);
        Assert.AreEqual(string.Empty, output.Declared);
    }

    [TestMethod]
    [DataRow("nats://example.com/a.b")]
    [DataRow("nats://example.com/svc.echo?request")]
    public async Task ExecuteAsync_OutputFails_EndsWithWriteErrorAndSendsNothingMore(string url)
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, "PONG\r\n", "MSG a 1 2\r\nhi\r\n");

        TransferResult result = await ExecuteAsync(connection, url, new FailingOutputStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 2 returned 0", result.ErrorMessage);
        // Core NATS has no acknowledgement: the last thing sent is still the PING that followed the opening lines.
        Assert.IsTrue(connection.Sent.EndsWith("PING\r\n", StringComparison.Ordinal));
    }

    private sealed class FailingOutputStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("full");
    }

    /// <summary>Records what was written when the bytes were declared unrepeatable (ADR-1692).</summary>
    private sealed class DeclaredOutputStream : MemoryStream
    {
        public string Declared { get; private set; } = string.Empty;

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            if (UnrepeatableOutput.IsDeclared)
            {
                Declared = System.Text.Encoding.UTF8.GetString(ToArray());
            }

            return Task.CompletedTask;
        }
    }
}
