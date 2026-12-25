using System.Net;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using TlsSignatureScheme = Curl.Tls.TlsSignatureScheme;

namespace Curl.Networking;

/// <summary>
/// The OpenSSL build's handshake message trace (BL-4009, ADR-0983): one
/// <see cref="TlsMessageEvent" /> per handshake message and change_cipher_spec the hand-built
/// client sends or receives, in wire order, and the negotiated group and peer signature type
/// on the <see cref="TlsHandshakeEvent" />.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_Tls13InTheOpenSslBuild_ReportsEveryHandshakeMessageInOrder()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", "OpenSSL");
        Diagnostics.Arrange("server", "Tls13TestServer, X25519, RSASSA-PSS");
        Diagnostics.Arrange("curves", "X25519");

        // BL-4052: the managed Tls13TestServer rather than SslStream, so the flight does not
        // hang on the platform's TLS 1.3 server (the Windows Server Schannel on CI's
        // windows-latest runners asked for a HelloRetryRequest, BL-4049, then answered the
        // hand-built ClientHello with a protocol_version alert; macOS has no TLS 1.3 server).
        var testServer = new Tls13TestServer(TestServerCredential.Rsa(TlsSignatureScheme.RsaPssRsaeSha256));
        var (result, _) = await HandshakeWithTestServerAsync(Provider(new TlsClientOptions(Insecure: true, Curves: "X25519"), OpenSslBuild), testServer, events);
        await using var connection = result.Connection!;
        var handshakeMessages = HandshakeMessagesOf(events);
        Diagnostics.Act("handshake messages", string.Join(" ", handshakeMessages));
        Diagnostics.Act("change_cipher_spec bytes", string.Join(" ", ChangeCipherSpecBytesOf(events)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        string[] expected = ["OUT 0304 1", "IN 0304 2", "IN 0304 8", "IN 0304 11", "IN 0304 15", "IN 0304 20", "OUT 0304 20"];
        CollectionAssert.AreEqual(expected, handshakeMessages);
        AssertEachHandshakeMessageIsWhole(events);
        Assert.IsTrue(ChangeCipherSpecBytesOf(events).All(bytes => bytes == "01"));
        Assert.IsNotNull(events.Handshakes[0].NegotiatedGroupName);
        Assert.AreEqual("RSASSA-PSS", events.Handshakes[0].PeerSignatureTypeName);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_Tls12InTheOpenSslBuild_ReportsBothHellosAsOfferedAndTheRestAsNegotiated()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", "OpenSSL");
        Diagnostics.Arrange("offered", "TLS 1.3 and TLS 1.2");
        Diagnostics.Arrange("server TLS protocol", SslProtocols.Tls12);

        var result = await HandshakeWithEchoServerAsync(new TlsClientOptions(Insecure: true), SslProtocols.Tls12, OpenSslBuild, events);
        await using var connection = result.Connection!;
        var messages = events.TlsMessages.Select(Describe).ToArray();
        Diagnostics.Act("messages", string.Join(" ", messages));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        string[] expected = ["OUT 0304 1", "IN 0304 2", "IN 0303 11", "IN 0303 12", "IN 0303 14", "OUT 0303 16", "OUT 0303 CCS", "OUT 0303 20"];
        CollectionAssert.AreEqual(expected, messages.Take(expected.Length).ToArray());
        Assert.AreEqual("IN 0303 20", messages[^1]);
        AssertEachHandshakeMessageIsWhole(events);
        Assert.IsNotNull(events.Handshakes[0].NegotiatedGroupName);
        Assert.IsNotNull(events.Handshakes[0].PeerSignatureTypeName);
    }

    // ADR-0985 (BL-4010): a connection whose handshake messages are traced names the trace as the reason
    // it runs on the hand-built client in the OpenSSL build, and the trace begins with the ClientHello.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_ConnectionTracedInTheOpenSslBuild_ReportsItsClientHello()
    {
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, TracesHandshakeMessages: true);
        Diagnostics.Arrange("build", "OpenSSL");
        Diagnostics.Arrange("untraced reason", TlsClientRouting.ReasonInBuild(options with { TracesHandshakeMessages = false }, OpenSslBuild) ?? "null");

        var reason = TlsClientRouting.ReasonInBuild(options, OpenSslBuild);
        var result = await HandshakeWithEchoServerAsync(Tls12Only(options), SslProtocols.Tls12, OpenSslBuild, events);
        await using var connection = result.Connection!;
        Diagnostics.Act("reason", reason ?? "null");
        Diagnostics.Act("first message", events.TlsMessages.Count == 0 ? "none" : Describe(events.TlsMessages[0]));

        Assert.AreEqual("the OpenSSL build traces the handshake messages, which SslStream does not show", reason);
        Assert.AreNotEqual(reason, TlsClientRouting.ReasonInBuild(options with { TracesHandshakeMessages = false }, OpenSslBuild));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(events.TlsMessages[0].Sent);
        Assert.AreEqual(TlsContentType.Handshake, events.TlsMessages[0].ContentType);
        Assert.AreEqual((byte)1, events.TlsMessages[0].Bytes.Span[0]);
        CollectionAssert.AreEqual(new[] { "header", "message" }, events.TlsOrder.Take(2).ToArray());
    }

    // STD-450 (BL-6710): OpenSSL's message callback is told of every record's five-byte header, the ClientHello's
    // before the ClientHello and the server's first record's before the ServerHello, which -v shows as
    // "} [5 bytes data]" and "{ [5 bytes data]".
    [TestMethod]
    public async Task AuthenticateAsClientAsync_Tls12InTheOpenSslBuild_ReportsEachRecordHeaderAheadOfItsMessages()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", "OpenSSL");

        var result = await HandshakeWithEchoServerAsync(Tls12Only(new TlsClientOptions(Insecure: true)), SslProtocols.Tls12, OpenSslBuild, events);
        await using var connection = result.Connection!;
        Diagnostics.Act("order", string.Join(" ", events.TlsOrder));
        Diagnostics.Act("headers", string.Join(" ", events.TlsRecordHeaders.Select(header => (header.Sent ? "OUT " : "IN ") + Convert.ToHexString(header.Bytes.Span))));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "header", "message", "trust", "header", "message" }, events.TlsOrder.Take(5).ToArray());
        var helloHeader = events.TlsRecordHeaders[0];
        Assert.IsTrue(helloHeader.Sent);
        Assert.AreEqual(5, helloHeader.Bytes.Length);
        Assert.AreEqual((byte)0x16, helloHeader.Bytes.Span[0]);
        Assert.IsFalse(events.TlsRecordHeaders[1].Sent);
        Assert.IsTrue(events.TlsMessages[1] is { Sent: false, ContentType: TlsContentType.Handshake });
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_InTheSchannelBuild_ReportsNoHandshakeMessage()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", "Schannel");

        var result = await HandshakeWithEchoServerAsync(Tls12Only(new TlsClientOptions(Insecure: true)), SslProtocols.Tls12, SchannelBuild, events);
        await using var connection = result.Connection!;
        Diagnostics.Act("messages", events.TlsMessages.Count);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsEmpty(events.TlsMessages);
    }

    private static async Task<ConnectResult> HandshakeWithEchoServerAsync(TlsClientOptions options, SslProtocols serverProtocols, bool matchesSchannelBuild, RecordingTransferEvents events)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        _ = RunEchoServerAsync(server, serverProtocols);
        return await Provider(options, matchesSchannelBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint, new IPEndPoint(IPAddress.Loopback, 50000)), CertificateHost, events, false, Http11, CancellationToken.None);
    }

    private static string Describe(TlsMessageEvent message) =>
        $"{(message.Sent ? "OUT" : "IN")} {message.ProtocolVersion:x4} {(message.ContentType == TlsContentType.Handshake ? message.Bytes.Span[0].ToString(System.Globalization.CultureInfo.InvariantCulture) : "CCS")}";

    private static string[] HandshakeMessagesOf(RecordingTransferEvents events) =>
        [.. events.TlsMessages.Where(message => message.ContentType == TlsContentType.Handshake).Select(Describe)];

    private static string[] ChangeCipherSpecBytesOf(RecordingTransferEvents events) =>
        [.. events.TlsMessages.Where(message => message.ContentType == TlsContentType.ChangeCipherSpec).Select(message => Convert.ToHexString(message.Bytes.Span))];

    // Each handshake message is reported whole: its four-byte header's length is the rest.
    private static void AssertEachHandshakeMessageIsWhole(RecordingTransferEvents events)
    {
        foreach (var message in events.TlsMessages.Where(message => message.ContentType == TlsContentType.Handshake))
        {
            var bytes = message.Bytes.Span;
            Assert.AreEqual((bytes[1] << 16) | (bytes[2] << 8) | bytes[3], bytes.Length - 4);
        }
    }
}
