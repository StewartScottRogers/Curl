using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-401 (BL-6681): curl's OpenSSL build, measured with curl 8.18.0 (OpenSSL 3.5.5) beside <c>openssl s_server</c>, prints
/// <c>TLSv1.3 (IN), TLS alert, close notify (256):</c> when the server closes, and for a TLS 1.3 server that answers a
/// missing client certificate after the handshake <c>TLSv1.3 (IN), TLS alert, unknown (628):</c>; the Schannel build words
/// neither through the OpenSSL trace.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private static async Task<(List<TlsMessageEvent> Alerts, string Failure)> ReadAfterServerAlertAsync(bool matchesSchannelBuild, byte[] alert)
    {
        using var pki = new OcspTestPki();
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var records = new Tls13RecordTestServer(serverStream, new Tls13TestServer(pki.LeafCredential));
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            await records.SendAsync(Curl.Tls.TlsContentType.Alert, alert);
        });
        var events = new RecordingTransferEvents();
        var result = await Provider(new TlsClientOptions(Insecure: true, MinimumVersion: TlsVersion.Tls13), matchesSchannelBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        events.TlsMessages.Clear();

        var failure = string.Empty;
        try
        {
            Assert.AreEqual(0, await result.Connection!.ReadAsync(new byte[8], CancellationToken.None));
            Assert.AreEqual(0, await result.Connection.ReadAsync(new byte[8], CancellationToken.None));
        }
        catch (Exception exception) when (exception is TlsAlertException or MissingCloseNotifyException)
        {
            failure = exception.GetType().Name;
        }

        await result.Connection!.DisposeAsync();
        return (events.TlsMessages.Where(message => message.ContentType == Curl.Protocol.Abstractions.TlsContentType.Alert && !message.Sent).ToList(), failure);
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildServerCloseNotify_ReportsOneReceivedCloseNotifyAlertOfTls13()
    {
        Diagnostics.Arrange("server", "TLS 1.3 sends close_notify");

        var (alerts, failure) = await ReadAfterServerAlertAsync(OpenSslBuild, [1, 0]);

        Diagnostics.Act("alerts reported, failure", $"{alerts.Count}, {failure}");
        Assert.HasCount(1, alerts);
        Assert.AreEqual(0x0304, alerts[0].ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 1, 0 }, alerts[0].Bytes.ToArray());
        Assert.AreEqual(string.Empty, failure);
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildServerCertificateRequiredAlert_ReportsTheAlertAndFailsWithSslReadText()
    {
        Diagnostics.Arrange("server", "TLS 1.3 sends the fatal alert certificate_required (116) after the handshake");

        var (alerts, failure) = await ReadAfterServerAlertAsync(OpenSslBuild, [2, 116]);

        Diagnostics.Act("alerts reported, failure", $"{alerts.Count}, {failure}");
        Assert.HasCount(1, alerts);
        Assert.AreEqual(0x0304, alerts[0].ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 2, 116 }, alerts[0].Bytes.ToArray());
        Assert.AreEqual(nameof(MissingCloseNotifyException), failure);
    }

    [TestMethod]
    public async Task ReadAsync_SchannelBuildServerAlerts_ReportsNoAlertThroughTheOpenSslTrace()
    {
        Diagnostics.Arrange("server", "TLS 1.3 sends certificate_required (116) after the handshake");

        var (alerts, failure) = await ReadAfterServerAlertAsync(SchannelBuild, [2, 116]);

        Diagnostics.Act("alerts reported, failure", $"{alerts.Count}, {failure}");
        Assert.IsEmpty(alerts);
        Assert.AreEqual(nameof(MissingCloseNotifyException), failure);
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildWarningAlert_ReportsItsLevelOne()
    {
        var events = new RecordingTransferEvents();
        await using var connection = new HandBuiltTlsConnection(new AlertStream(), new StreamConnection(new MemoryStream(), ServerEndPoint), null, "unused", matchesOpenSslBuild: true)
        {
            TraceEvents = events,
            TraceWireVersion = 0x0303,
        };

        await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.HasCount(1, events.TlsMessages);
        Assert.AreEqual(0x0303, events.TlsMessages[0].ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 1, 90 }, events.TlsMessages[0].Bytes.ToArray());
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildEmptyBufferReadingZero_ReportsNoCloseNotify()
    {
        var events = new RecordingTransferEvents();
        await using var connection = new HandBuiltTlsConnection(new MemoryStream(), new StreamConnection(new MemoryStream(), ServerEndPoint), null, "unused", matchesOpenSslBuild: true)
        {
            TraceEvents = events,
            TraceWireVersion = 0x0304,
        };

        var read = await connection.ReadAsync(Memory<byte>.Empty, CancellationToken.None);

        Assert.AreEqual(0, read);
        Assert.IsEmpty(events.TlsMessages);
    }

    private sealed class AlertStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => 0;

        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(TlsAlertDescription.UserCanceled, isFromServer: true) { IsWarning = true };

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
