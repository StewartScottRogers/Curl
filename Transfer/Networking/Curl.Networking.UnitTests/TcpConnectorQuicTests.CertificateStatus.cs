using System.Security.Cryptography;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// <c>--cert-status</c> over QUIC, measured with curl 8.24.0 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1) against a server that
/// staples each of these responses (BL-7137, ADR-1795).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private const string StatusFailed = "SSL server certificate status verification FAILED";

    private const string NotVerified = "OCSP response verification failed";

    private const string WrongPin = "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    /// <summary>A response a server staples, or none.</summary>
    public enum Staple
    {
        None,
        Good,
        GoodFromADelegatedResponder,

        /// <summary>A good response with two more bytes after it.</summary>
        GoodWithBytesAfterIt,
        Revoked,

        /// <summary>A response that says revoked, with a good one after it.</summary>
        RevokedThenGood,
        Unknown,
        Expired,
        RevokedAndExpired,
        NotYetValid,
        WithACorruptSignature,
        SignedByAnotherKey,
        SignedByAnUnauthorisedResponder,
        ForAnotherCertificate,
        Unsuccessful,
        Garbage,

        /// <summary>An <c>OCSPResponse</c> whose <c>response</c> is no <c>BasicOCSPResponse</c>.</summary>
        WithoutABasicResponse,
    }

    public static IEnumerable<object[]> RefusedStaples()
    {
        (Staple Staple, string[] Reason, string ReasonUnderInsecure)[] cases =
        [
            (Staple.None, ["No OCSP response received"], "No OCSP response received"),
            (Staple.Revoked, ["SSL certificate status: revoked (1)", "SSL certificate revocation reason: keyCompromise (1)"], NotVerified),
            (Staple.RevokedThenGood, ["SSL certificate status: revoked (1)", "SSL certificate revocation reason: keyCompromise (1)"], NotVerified),
            (Staple.Unknown, ["SSL certificate status: unknown (2)"], NotVerified),
            (Staple.Expired, ["OCSP response has expired"], NotVerified),
            (Staple.RevokedAndExpired, ["OCSP response has expired"], NotVerified),
            (Staple.NotYetValid, ["OCSP response has expired"], NotVerified),
            (Staple.WithACorruptSignature, [NotVerified], NotVerified),
            (Staple.SignedByAnotherKey, [NotVerified], NotVerified),
            (Staple.SignedByAnUnauthorisedResponder, [NotVerified], NotVerified),
            (Staple.ForAnotherCertificate, ["Could not find certificate ID in OCSP response"], NotVerified),
            (Staple.Unsuccessful, ["Invalid OCSP response status: trylater (3)"], "Invalid OCSP response status: trylater (3)"),
            (Staple.Garbage, ["Invalid OCSP response"], "Invalid OCSP response"),
            (Staple.WithoutABasicResponse, ["Invalid OCSP response"], "Invalid OCSP response"),
        ];
        foreach (var (staple, reason, reasonUnderInsecure) in cases)
        {
            // The OpenSSL build refuses an unreadable one inside the handshake: see the test for that.
            foreach (var matchesSchannelBuild in staple == Staple.Garbage ? new[] { true } : [true, false])
            {
                yield return [staple, matchesSchannelBuild, false, reason];
                yield return [staple, matchesSchannelBuild, true, new[] { reasonUnderInsecure }];
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(RefusedStaples))]
    public async Task ConnectMultiplexedAsync_WithCertStatusAndAStapleThatIsNotGood_FailsWithExit91AndCurlsLines(Staple staple, bool matchesSchannelBuild, bool insecure, string[] reason)
    {
        var (result, events, server) = await ConnectWithCertStatusAsync(staple, matchesSchannelBuild, insecure);

        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, result.ExitCode, result.ErrorMessage);
        Assert.IsNull(result.Connection);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {StatusFailed}", result.ErrorMessage);
        string[] expected = ["  Trying 127.0.0.1:443...", .. reason, $"QUIC connect to 127.0.0.1 port 443 failed: {StatusFailed}", result.ErrorMessage!];
        CollectionAssert.AreEqual(expected, events.Info.TakeLast(expected.Length).ToArray(), string.Join('\n', events.Info));
        var handshake = events.Handshakes.Single();
        Assert.IsTrue(handshake.Failed);
        Assert.IsTrue(handshake.IsQuic);
        Assert.AreEqual(!insecure, handshake.CertificateVerified);
        var close = server.ClientPackets.SelectMany(packet => packet.Frames).OfType<QuicConnectionCloseFrame>().First();
        Assert.AreEqual((ulong)QuicTransportErrorCode.InternalError, close.ErrorCode);
    }

    [TestMethod]
    [DataRow(Staple.Good, true, true, DisplayName = "Windows build")]
    [DataRow(Staple.Good, false, true, DisplayName = "OpenSSL build")]
    [DataRow(Staple.GoodFromADelegatedResponder, true, true, DisplayName = "Windows build, delegated responder")]
    [DataRow(Staple.GoodFromADelegatedResponder, false, true, DisplayName = "OpenSSL build, delegated responder")]
    [DataRow(Staple.GoodWithBytesAfterIt, true, true, DisplayName = "Windows build, bytes after the response")]
    [DataRow(Staple.GoodWithBytesAfterIt, false, true, DisplayName = "OpenSSL build, bytes after the response")]
    [DataRow(Staple.Good, true, false, DisplayName = "Windows build, issuer not sent")]
    [DataRow(Staple.Good, false, false, DisplayName = "OpenSSL build, issuer not sent")]
    public async Task ConnectMultiplexedAsync_WithCertStatusAndAGoodStaple_ConnectsAndGivesTheStatus(Staple staple, bool matchesSchannelBuild, bool sendsIssuer)
    {
        var (result, events, _) = await ConnectWithCertStatusAsync(staple, matchesSchannelBuild, insecure: false, sendsIssuer);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        Assert.AreEqual("SSL certificate status: good (0)", events.Info[^1]);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_WithCertStatusUnderInsecureAndAGoodStaple_FailsAsNoResponderIsTrusted(bool matchesSchannelBuild)
    {
        var (result, events, _) = await ConnectWithCertStatusAsync(Staple.Good, matchesSchannelBuild, insecure: true);

        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, result.ExitCode);
        Assert.Contains(NotVerified, events.Info);
    }

    [TestMethod]
    [DataRow(Staple.None, false, CurlExitCode.SslInvalidCertStatus, "No OCSP response received", DisplayName = "no staple")]
    [DataRow(Staple.None, true, CurlExitCode.SslInvalidCertStatus, "No OCSP response received", DisplayName = "no staple, -k")]
    [DataRow(Staple.Good, false, CurlExitCode.SslPinnedPubKeyNotMatch, "SSL: public key does not match pinned public key", DisplayName = "good staple")]
    public async Task ConnectMultiplexedAsync_WithCertStatusAndAPinThatDiffers_JudgesTheStatusFirst(Staple staple, bool insecure, CurlExitCode expected, string reason)
    {
        var (result, events, _) = await ConnectWithCertStatusAsync(staple, matchesSchannelBuild: false, insecure, pinnedPublicKey: WrongPin);

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(reason, events.Info[^3]);
        var status = events.Info.IndexOf("SSL certificate status: good (0)");
        var hash = events.Info.FindIndex(line => line.StartsWith(" public key hash: sha256//", StringComparison.Ordinal));
        Assert.AreEqual(staple == Staple.Good, status >= 0);
        Assert.AreEqual(staple == Staple.Good, hash > status);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheServerIsGoneBeforeTheClose_StillRefusesTheStatus()
    {
        var (result, _, _) = await ConnectWithCertStatusAsync(Staple.None, matchesSchannelBuild: false, insecure: false, sendFailsAfterTheHandshake: true);

        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, result.ExitCode);
    }

    // Measured with curl 8.24.0 on Linux (OpenSSL 4.1.1), BL-7144, ADR-1868. -k does not help.
    [TestMethod]
    [DataRow(Staple.Garbage, true, false, DisplayName = "unreadable, --cert-status")]
    [DataRow(Staple.Garbage, true, true, DisplayName = "unreadable, --cert-status -k")]
    [DataRow(Staple.Garbage, false, false, DisplayName = "unreadable, not asked for")]
    [DataRow(Staple.Good, false, false, DisplayName = "good, not asked for")]
    [DataRow(Staple.Good, false, true, DisplayName = "good, not asked for, -k")]
    public async Task ConnectMultiplexedAsync_OnTheOpenSslBuildWithAStapleItRefusesToRead_FailsWithExit60AndNoReason(Staple staple, bool requiresStatus, bool insecure)
    {
        var (result, events, _) = await ConnectWithCertStatusAsync(staple, matchesSchannelBuild: false, insecure, requiresStatus: requiresStatus);

        const string Refused = "SSL peer certificate or SSH remote key was not OK";
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {Refused}", result.ErrorMessage);
        string[] expected = ["  Trying 127.0.0.1:443...", $"QUIC connect to 127.0.0.1 port 443 failed: {Refused}", result.ErrorMessage!];
        CollectionAssert.AreEqual(expected, events.Info.TakeLast(expected.Length).ToArray(), string.Join('\n', events.Info));
        Assert.IsEmpty(events.Handshakes);
        Assert.IsEmpty(result.PeerCertificates);
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, events.VerifyResults.Single().VerifyResult);
    }

    // Measured with curl 8.24.0 on Windows (LibreSSL).
    [TestMethod]
    [DataRow(Staple.Garbage, false)]
    [DataRow(Staple.Garbage, true)]
    [DataRow(Staple.Revoked, false)]
    public async Task ConnectMultiplexedAsync_OnTheWindowsBuildWithAStapleNotAskedFor_ConnectsAndSaysNothingOfIt(Staple staple, bool insecure)
    {
        var (result, events, _) = await ConnectWithCertStatusAsync(staple, matchesSchannelBuild: true, insecure, requiresStatus: false);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        Assert.IsFalse(events.Info.Any(line => line.Contains("OCSP", StringComparison.Ordinal) || line.Contains("certificate status", StringComparison.Ordinal)), string.Join('\n', events.Info));
    }

    [TestMethod]
    [DataRow(true, true, DisplayName = "Windows build, --cert-status")]
    [DataRow(false, true, DisplayName = "OpenSSL build, --cert-status")]
    [DataRow(true, false, DisplayName = "Windows build")]
    [DataRow(false, false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_AsksForAStapleOnlyWithCertStatus(bool matchesSchannelBuild, bool requiresStatus)
    {
        var server = Server();
        var opener = new QuicServerChannelOpener { ServerFor = _ => server };
        var options = new TlsClientOptions(Insecure: true, RequireCertificateStatus: requiresStatus);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), LocalhostTarget());

        await using var connection = result.Connection;
        TlsExtensionType[] offered = [.. server.Tls!.ClientHello!.Extensions.Select(extension => extension.Type)];
        Assert.AreEqual(requiresStatus, offered.Contains(TlsExtensionType.StatusRequest));
        if (requiresStatus)
        {
            Assert.AreEqual(TlsExtensionType.StatusRequest, offered[Array.IndexOf(offered, TlsExtensionType.SupportedGroups) + 1]);
        }
    }

    private async Task<(MultiplexedConnectResult Result, RecordingTransferEvents Events, QuicTestServer Server)> ConnectWithCertStatusAsync(
        Staple staple,
        bool matchesSchannelBuild,
        bool insecure,
        bool sendsIssuer = true,
        string? pinnedPublicKey = null,
        bool sendFailsAfterTheHandshake = false,
        bool requiresStatus = true)
    {
        Diagnostics.Arrange("staple", staple);
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);
        Diagnostics.Arrange("insecure", insecure);
        using var pki = new OcspTestPki();
        var server = new QuicTestServer
        {
            PresentedCertificate = (pki.Leaf.RawData, pki.LeafKey),
            IssuerCertificates = sendsIssuer ? [pki.Ca.RawData] : [],
            StapledOcspResponse = StapleOf(staple, pki),
        };
        var opener = new QuicServerChannelOpener { ServerFor = _ => server, SendFailsAfterTheHandshake = sendFailsAfterTheHandshake };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(
            Insecure: insecure,
            CaCertificateFile: WriteFile("ocsp-ca.pem", pki.Ca.ExportCertificatePem()),
            RequireCertificateStatus: requiresStatus,
            PinnedPublicKey: pinnedPublicKey);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), LocalhostTarget(events));

        ActEvents(events);
        return (result, events, server);
    }

    private static byte[]? StapleOf(Staple staple, OcspTestPki pki)
    {
        var good = pki.Response(new ManualTimeProvider().GetUtcNow());
        return staple switch
        {
            Staple.None => null,
            Staple.Good => good.Build(),
            Staple.GoodFromADelegatedResponder => SignedByAResponder(good, pki, OcspTestPki.OcspSigningOid),
            Staple.GoodWithBytesAfterIt => [.. good.Build(), 0, 0],
            Staple.RevokedThenGood => [.. (good with { CertStatus = OcspStapleStatus.Revoked, RevocationReason = 1 }).Build(), .. good.Build()],
            Staple.Revoked => (good with { CertStatus = OcspStapleStatus.Revoked, RevocationReason = 1 }).Build(),
            Staple.Unknown => (good with { CertStatus = OcspStapleStatus.Unknown }).Build(),
            Staple.Expired => (good with { NextUpdateOffset = TimeSpan.FromMinutes(-10) }).Build(),
            Staple.RevokedAndExpired => (good with { CertStatus = OcspStapleStatus.Revoked, RevocationReason = 1, NextUpdateOffset = TimeSpan.FromMinutes(-10) }).Build(),
            Staple.NotYetValid => (good with { ThisUpdateOffset = TimeSpan.FromMinutes(10) }).Build(),
            Staple.WithACorruptSignature => (good with { CorruptSignature = true }).Build(),
            Staple.SignedByAnotherKey => SignedByAnotherKey(good),
            Staple.SignedByAnUnauthorisedResponder => SignedByAResponder(good, pki),
            Staple.ForAnotherCertificate => (good with { SerialNumber = [9, 9] }).Build(),
            Staple.Unsuccessful => (good with { ResponseStatus = 3, OmitResponseBytes = true }).Build(),
            Staple.WithoutABasicResponse => Convert.FromHexString("30160A0100A011300F06092B060105050730010104020102"),
            _ => [1, 2, 3, 4],
        };
    }

    private static byte[] SignedByAnotherKey(OcspResponseBuilder response)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (response with { Signer = OcspResponseBuilder.EcdsaSigner(key) }).Build();
    }

    private static byte[] SignedByAResponder(OcspResponseBuilder response, OcspTestPki pki, params string[] keyUsages)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var responder = pki.IssueResponder(key, keyUsages);
        return (response with { Signer = OcspResponseBuilder.EcdsaSigner(key), ResponderName = responder.SubjectName.RawData, Certificates = [responder.RawData] }).Build();
    }
}
