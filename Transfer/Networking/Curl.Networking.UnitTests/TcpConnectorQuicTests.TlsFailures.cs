using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What a QUIC handshake the client itself ends prints, measured with curl 8.24.0 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1)
/// against a server with each of these faults (BL-7282, ADR-1895).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private const string CertificateNotOk = "SSL peer certificate or SSH remote key was not OK";

    private const TlsExtensionType UnknownExtension = (TlsExtensionType)0xFE00;

    /// <summary>What a server does wrong in its TLS handshake.</summary>
    public enum HandshakeFault
    {
        None,
        WrongCertificateVerify,
        WrongFinished,
        EncryptedExtensionsCutOff,
        NoCertificate,
        SelectsNoTls13,
        SelectsASuiteNotOffered,
        FinishedInPlaceOfEncryptedExtensions,
        SignsWithASchemeNotOffered,
        AnExtensionTwice,
        KeyShareInEncryptedExtensions,
        AnotherApplicationProtocol,
        NoApplicationProtocol,
        NoTransportParameters,
        UndecodableTransportParameters,
        AnotherConnectionId,
        UnknownExtensionInEncryptedExtensions,
        UnknownExtensionBesideTheCertificate,
        EarlyDataInEncryptedExtensions,
        TimestampBesideTheCertificate,
    }

    public static IEnumerable<object[]> FaultsRefusedWithoutAReason() =>
        from fault in new[]
        {
            HandshakeFault.WrongCertificateVerify,
            HandshakeFault.WrongFinished,
            HandshakeFault.EncryptedExtensionsCutOff,
            HandshakeFault.NoCertificate,
            HandshakeFault.SelectsNoTls13,
            HandshakeFault.SelectsASuiteNotOffered,
            HandshakeFault.FinishedInPlaceOfEncryptedExtensions,
            HandshakeFault.SignsWithASchemeNotOffered,
            HandshakeFault.AnExtensionTwice,
            HandshakeFault.KeyShareInEncryptedExtensions,
            HandshakeFault.AnotherApplicationProtocol,
            HandshakeFault.NoApplicationProtocol,
        }
        from matchesSchannelBuild in new[] { true, false }
        select new object[] { fault, matchesSchannelBuild };

    [TestMethod]
    [DynamicData(nameof(FaultsRefusedWithoutAReason))]
    [DataRow(HandshakeFault.EarlyDataInEncryptedExtensions, false)]
    [DataRow(HandshakeFault.TimestampBesideTheCertificate, false)]
    public Task ConnectMultiplexedAsync_WithATlsFaultOfTheServer_FailsWithExit60AndNoReason(HandshakeFault fault, bool matchesSchannelBuild) =>
        AssertEndsWithNoReasonAsync(fault, matchesSchannelBuild, CurlExitCode.PeerFailedVerification, CertificateNotOk);

    [TestMethod]
    [DataRow(HandshakeFault.NoTransportParameters, true)]
    [DataRow(HandshakeFault.NoTransportParameters, false)]
    [DataRow(HandshakeFault.UndecodableTransportParameters, true)]
    [DataRow(HandshakeFault.UndecodableTransportParameters, false)]
    [DataRow(HandshakeFault.AnotherConnectionId, true)]
    [DataRow(HandshakeFault.AnotherConnectionId, false)]
    public Task ConnectMultiplexedAsync_WithTransportParametersItRefuses_FailsWithExit56AndNoReason(HandshakeFault fault, bool matchesSchannelBuild) =>
        AssertEndsWithNoReasonAsync(fault, matchesSchannelBuild, CurlExitCode.RecvError, "Failure when receiving data from the peer");

    // OpenSSL and LibreSSL pass over an extension they do not know; LibreSSL knows neither of the last two.
    [TestMethod]
    [DataRow(HandshakeFault.None, true)]
    [DataRow(HandshakeFault.None, false)]
    [DataRow(HandshakeFault.UnknownExtensionInEncryptedExtensions, true)]
    [DataRow(HandshakeFault.UnknownExtensionInEncryptedExtensions, false)]
    [DataRow(HandshakeFault.UnknownExtensionBesideTheCertificate, true)]
    [DataRow(HandshakeFault.UnknownExtensionBesideTheCertificate, false)]
    [DataRow(HandshakeFault.EarlyDataInEncryptedExtensions, true)]
    [DataRow(HandshakeFault.TimestampBesideTheCertificate, true)]
    public async Task ConnectMultiplexedAsync_WithAnExtensionTheTlsLibraryDoesNotKnow_Connects(HandshakeFault fault, bool matchesSchannelBuild)
    {
        var (result, events) = await ConnectToFaultyServerAsync(fault, matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        Assert.IsTrue(events.Handshakes.Single().CertificateVerified);
    }

    private async Task AssertEndsWithNoReasonAsync(HandshakeFault fault, bool matchesSchannelBuild, CurlExitCode exitCode, string words)
    {
        var (result, events) = await ConnectToFaultyServerAsync(fault, matchesSchannelBuild);

        Assert.AreEqual(exitCode, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {words}", result.ErrorMessage);
        string[] expected = ["  Trying 127.0.0.1:443...", $"QUIC connect to 127.0.0.1 port 443 failed: {words}", result.ErrorMessage!];
        CollectionAssert.AreEqual(expected, events.Info.TakeLast(expected.Length).ToArray(), string.Join('\n', events.Info));
        Assert.IsEmpty(result.PeerCertificates);
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, events.VerifyResults[^1].VerifyResult);
    }

    private async Task<(MultiplexedConnectResult Result, RecordingTransferEvents Events)> ConnectToFaultyServerAsync(HandshakeFault fault, bool matchesSchannelBuild)
    {
        Diagnostics.Arrange("server's fault", fault);
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);
        using var pki = new OcspTestPki();
        var server = new QuicTestServer
        {
            PresentedCertificate = (pki.Leaf.RawData, pki.LeafKey),
            IssuerCertificates = [pki.Ca.RawData],
            ReplaceMessage = MessagesWith(fault),
            ApplicationProtocol = fault switch { HandshakeFault.NoApplicationProtocol => null, HandshakeFault.AnotherApplicationProtocol => "h9", _ => "h3" },
            EncodeTransportParameters = parameters => TransportParametersWith(fault, parameters),
        };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(CaCertificateFile: WriteFile("ocsp-ca.pem", pki.Ca.ExportCertificatePem()));

        var result = await ConnectMultiplexedAsync(Connector(new QuicServerChannelOpener { ServerFor = _ => server }, new ManualTimeProvider(), options, matchesSchannelBuild), LocalhostTarget(events));

        ActEvents(events);
        return (result, events);
    }

    private static byte[]? TransportParametersWith(HandshakeFault fault, QuicTransportParameters parameters) => fault switch
    {
        HandshakeFault.NoTransportParameters => null,
        HandshakeFault.UndecodableTransportParameters => [1, 9, 0],
        HandshakeFault.AnotherConnectionId => (parameters with { InitialSourceConnectionId = [1] }).Encode(),
        _ => parameters.Encode(),
    };

    private static Func<HandshakeType, byte[], byte[]> MessagesWith(HandshakeFault fault) => fault switch
    {
        HandshakeFault.WrongCertificateVerify => Replacing(HandshakeType.CertificateVerify, body => [.. body[..^1], (byte)(body[^1] ^ 1)]),
        HandshakeFault.WrongFinished => Replacing(HandshakeType.Finished, body => [.. body[..^1], (byte)(body[^1] ^ 1)]),
        HandshakeFault.EncryptedExtensionsCutOff => Replacing(HandshakeType.EncryptedExtensions, body => body[..^1]),
        HandshakeFault.NoCertificate => Replacing(HandshakeType.Certificate, _ => [0, 0, 0, 0]),
        HandshakeFault.SelectsNoTls13 => ReplacingHello(hello => hello with { Extensions = [.. hello.Extensions.Where(extension => extension.Type != TlsExtensionType.SupportedVersions)] }),
        HandshakeFault.SelectsASuiteNotOffered => ReplacingHello(hello => hello with { CipherSuite = 0x1305 }),
        HandshakeFault.FinishedInPlaceOfEncryptedExtensions => (type, message) => type == HandshakeType.EncryptedExtensions ? new HandshakeMessage(HandshakeType.Finished, new byte[32]).Encode() : message,
        HandshakeFault.SignsWithASchemeNotOffered => Replacing(HandshakeType.CertificateVerify, body => [0x02, 0x01, .. body[2..]]),
        HandshakeFault.AnExtensionTwice => ReplacingEncryptedExtensions(extensions => [.. extensions, extensions[0]]),
        HandshakeFault.KeyShareInEncryptedExtensions => Sending(TlsExtensionType.KeyShare, 0, 0),
        HandshakeFault.UnknownExtensionInEncryptedExtensions => Sending(UnknownExtension),
        HandshakeFault.EarlyDataInEncryptedExtensions => Sending(TlsExtensionType.EarlyData),
        HandshakeFault.UnknownExtensionBesideTheCertificate => SendingBesideTheCertificate(UnknownExtension),
        HandshakeFault.TimestampBesideTheCertificate => SendingBesideTheCertificate((TlsExtensionType)18, 0, 4, 0, 2, 1, 1),
        _ => (_, message) => message,
    };

    private static Func<HandshakeType, byte[], byte[]> Replacing(HandshakeType replaced, Func<byte[], byte[]> change) =>
        (type, message) => type == replaced ? new HandshakeMessage(type, change(BodyOf(message))).Encode() : message;

    private static Func<HandshakeType, byte[], byte[]> ReplacingHello(Func<ServerHello, ServerHello> change) =>
        (type, message) => type == HandshakeType.ServerHello ? change(ServerHello.Decode(BodyOf(message)).Value).Encode() : message;

    private static Func<HandshakeType, byte[], byte[]> ReplacingEncryptedExtensions(Func<IReadOnlyList<TlsExtension>, IReadOnlyList<TlsExtension>> change) =>
        (type, message) => type == HandshakeType.EncryptedExtensions ? new EncryptedExtensions(change(EncryptedExtensions.Decode(BodyOf(message)).Value.Extensions)).Encode() : message;

    private static Func<HandshakeType, byte[], byte[]> Sending(TlsExtensionType added, params byte[] data) =>
        ReplacingEncryptedExtensions(extensions => [.. extensions, new TlsExtension(added, data)]);

    private static Func<HandshakeType, byte[], byte[]> SendingBesideTheCertificate(TlsExtensionType added, params byte[] data) => (type, message) =>
    {
        if (type != HandshakeType.Certificate)
        {
            return message;
        }

        var sent = CertificateMessage.Decode(BodyOf(message)).Value;
        return (sent with { CertificateList = [sent.CertificateList[0] with { Extensions = [new TlsExtension(added, data)] }, .. sent.CertificateList.Skip(1)] }).Encode();
    };

    private static byte[] BodyOf(byte[] message) => message[HandshakeMessage.HeaderLength..];
}
