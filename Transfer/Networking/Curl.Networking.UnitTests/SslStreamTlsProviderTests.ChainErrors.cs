using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins what the Schannel build reports for a chain from a private root, measured by
/// BL-150 against curl 8.21.0's Schannel build with <c>--cacert root.pem</c> (BL-368): a
/// leaf out of its validity period, an intermediate not sent, and a CA with no revocation
/// endpoint, which ADR-0321 fails unless <c>--ssl-no-revoke</c> is given; and, against the
/// system store, the exit 35 Schannel gives a certificate that is only out of date.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileHoldingARootWithoutRevocationEndpointInTheSchannelBuild_ReportsTheRevocationStatusIsUnknown()
    {
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile), SchannelBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual("schannel: the revocation status is unknown", result.Result.ErrorMessage);
        Assert.IsTrue(result.PlaintextDisposed);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileHoldingARootWithoutRevocationEndpointAndSkipRevocationCheckInTheSchannelBuild_Succeeds()
    {
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), SchannelBuild),
            leaf);

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.Result.ExitCode, result.Result.ErrorMessage);
        await result.Result.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileHoldingARootWithoutRevocationEndpointInTheOpenSslBuild_Succeeds()
    {
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile), OpenSslBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.Result.ExitCode, result.Result.ErrorMessage);
        await result.Result.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(SchannelBuild)]
    [DataRow(OpenSslBuild)]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileHoldingARootWithoutRevocationEndpointAndAnotherKeysHashPinned_FailsWithExit90(bool matchesSchannelBuild)
    {
        // curl 8.21.0 Schannel -sS --cacert root.pem --pinnedpubkey sha256//<wrong>, a private
        // root with no revocation endpoint -> exit 90: the pin is judged before the chain
        // (measured 2026-10-15, BL-2270; upstream test2035, test2038, test2042). The OpenSSL
        // build accepts the chain and refuses the pin.
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, PinnedPublicKey: WrongPin), matchesSchannelBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.SslPinnedPubKeyNotMatch, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.Result.ExitCode);
        Assert.AreEqual(TlsFailureMessages.PinnedPublicKeyMismatch, result.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileHoldingARootWithoutRevocationEndpointAndTheServerKeysHashPinnedInTheSchannelBuild_ReportsTheRevocationStatusIsUnknown()
    {
        // curl 8.21.0 Schannel -sS --cacert root.pem --pinnedpubkey sha256//<right> -> exit 60,
        // "schannel: the revocation status is unknown" (measured 2026-10-15, BL-2270).
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());
        var pin = PinnedPublicKey.HashPrefix + PinnedPublicKey.HashOf(leaf.PublicKey.ExportSubjectPublicKeyInfo());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, PinnedPublicKey: pin), SchannelBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual("schannel: the revocation status is unknown", result.Result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(-10, -5)]
    [DataRow(5, 10)]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileAndALeafOutOfItsValidityPeriodInTheSchannelBuild_ReportsTheChainIsNotTimeValid(
        int notBeforeDays,
        int notAfterDays)
    {
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(
            root, DateTimeOffset.UtcNow.AddDays(notBeforeDays), DateTimeOffset.UtcNow.AddDays(notAfterDays));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile), SchannelBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual(
            "schannel: this certificate or one of the certificates in the certificate chain is not time valid",
            result.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithCaCertificateFileAndTheIntermediateNotSentInTheSchannelBuild_ReportsTheChainIsIncomplete()
    {
        using var root = CreateRootAuthority();
        using var intermediate = CreateIntermediateAuthority(root);
        using var leaf = CreateServerLeaf(intermediate, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root.pem", root.ExportCertificatePem());

        var result = await HandshakeWithServerCertificateAsync(
            new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile), SchannelBuild), leaf);

        Diagnostics.Assert("exit code", CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.Result.ExitCode);
        Assert.AreEqual("schannel: the certificate chain is incomplete", result.Result.ErrorMessage);
    }

    // The system store cannot be made to trust a test root, so the trusted-but-expired chain
    // Schannel refuses with SEC_E_CERT_EXPIRED is built here and handed to the check.
    [TestMethod]
    public void VerifyPeer_WithATrustedButExpiredChainAndNoCaCertificateFileInTheSchannelBuild_IsExit35CertExpired()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(), SchannelBuild);
        using var chain = BuildTrustedChainOutOfDate();

        Diagnostics.Arrange("policy errors", $"RemoteCertificateChainErrors, chain status {string.Join(",", chain.ChainStatus.Select(status => status.Status))}");

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateChainErrors, chain, CertificateHost, []);

        Diagnostics.Act("failure", failure);
        Diagnostics.Assert("failure is set", true, failure is not null);
        Assert.AreEqual(
            (CurlExitCode.SslConnectError,
                "schannel: next InitializeSecurityContext failed: SEC_E_CERT_EXPIRED (0x80090328) - The received certificate has expired."),
            failure);
    }

    [TestMethod]
    public void VerifyPeer_WithATrustedButExpiredChainAndACaCertificateFileInTheSchannelBuild_IsExit60NotTimeValid()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: "root.pem"), SchannelBuild);
        using var chain = BuildTrustedChainOutOfDate();

        Diagnostics.Arrange("policy errors", $"RemoteCertificateChainErrors, chain status {string.Join(",", chain.ChainStatus.Select(status => status.Status))}");

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateChainErrors, chain, CertificateHost, []);

        Diagnostics.Act("failure", failure);
        Diagnostics.Assert("failure is set", true, failure is not null);
        Assert.AreEqual(
            (CurlExitCode.PeerFailedVerification,
                "schannel: this certificate or one of the certificates in the certificate chain is not time valid"),
            failure);
    }

    [TestMethod]
    public void VerifyPeer_WithAnUntrustedChainAndNoCaCertificateFileInTheSchannelBuild_IsExit60UntrustedRoot()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(), SchannelBuild);
        using var chain = new X509Chain();

        Diagnostics.Arrange("policy errors", $"RemoteCertificateChainErrors, chain status {string.Join(",", chain.ChainStatus.Select(status => status.Status))}");

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateChainErrors, chain, CertificateHost, []);

        Diagnostics.Act("failure", failure);
        Diagnostics.Assert("failure is set", true, failure is not null);
        Assert.AreEqual(
            (CurlExitCode.PeerFailedVerification,
                "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted."),
            failure);
    }

    // CURLOPT_SSL_VERIFYPEER 0 with CURLOPT_SSL_VERIFYHOST on: the name still counts (upstream test2118).
    [TestMethod]
    [DataRow(SchannelBuild)]
    [DataRow(OpenSslBuild)]
    public void VerifyPeer_InsecureButCheckingTheHostNameWithAWrongNameUntrustedCertificate_IsExit60(bool matchesSchannelBuild)
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), matchesSchannelBuild);
        using var chain = BuildUntrustedChainForCertificateHost();
        const SslPolicyErrors errors = SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;

        Diagnostics.Arrange("policy errors", errors);

        var failure = provider.VerifyPeer(errors, chain, "localhost.nn", []);

        Diagnostics.Act("failure", failure);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
    }

    [TestMethod]
    [DataRow(SchannelBuild)]
    [DataRow(OpenSslBuild)]
    public void VerifyPeer_InsecureButCheckingTheHostNameWithARightNameUntrustedCertificate_Accepts(bool matchesSchannelBuild)
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), matchesSchannelBuild);
        using var chain = new X509Chain();

        Diagnostics.Arrange("policy errors", SslPolicyErrors.RemoteCertificateChainErrors);

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateChainErrors, chain, CertificateHost, []);

        Diagnostics.Act("failure", failure);
        Assert.IsNull(failure);
    }

    [TestMethod]
    public void VerifyPeer_InsecureWithAWrongNameCertificate_Accepts()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), SchannelBuild);
        using var chain = new X509Chain();

        Diagnostics.Arrange("policy errors", SslPolicyErrors.RemoteCertificateNameMismatch);

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateNameMismatch, chain, "localhost.nn", []);

        Diagnostics.Act("failure", failure);
        Assert.IsNull(failure);
    }

    // BL-5855 (STD-187), BL-6745: on the OpenSSL build the host's trailing dot is ignored and a dNSName's is not (curl 8.24.0).
    [TestMethod]
    public void VerifyPeer_InsecureButCheckingTheHostNameWithATrailingDotAlternativeName_RefusesOnOpenSslBuild()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), OpenSslBuild);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}.", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(CertificateHost + ".");
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.Build(certificate);
        const SslPolicyErrors errors = SslPolicyErrors.RemoteCertificateNameMismatch;

        Diagnostics.Arrange("policy errors", errors);

        var failure = provider.VerifyPeer(errors, chain, CertificateHost, []);

        Diagnostics.Act("failure", failure);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
    }

    [TestMethod]
    public void VerifyPeer_InsecureButCheckingTheHostNameWithATrailingDotOnTheHost_AcceptsOnOpenSslBuild()
    {
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), OpenSslBuild);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(CertificateHost);
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.Build(certificate);

        var failure = provider.VerifyPeer(SslPolicyErrors.RemoteCertificateNameMismatch, chain, CertificateHost + ".", []);

        Diagnostics.Act("failure", failure);
        Assert.IsNull(failure);
    }

    // A self-signed certificate naming CertificateHost, its chain built against no trusted root.
    private static X509Chain BuildUntrustedChainForCertificateHost()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(CertificateHost);
        request.CertificateExtensions.Add(names.Build());
        var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.Build(certificate);
        return chain;
    }

    private static X509Chain BuildTrustedChainOutOfDate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        // Not disposed: the chain policy's trust store keeps listing it after this returns.
        var expired = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(expired);
        chain.Build(expired);
        return chain;
    }

    // A private root with no revocation endpoint, valid for years either side of now, so a
    // leaf out of its own validity period is still nested inside the root's.
    private static X509Certificate2 CreateRootAuthority()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=BL368 Test Root", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
    }

    private static X509Certificate2 CreateIntermediateAuthority(X509Certificate2 root)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=BL368 Test Intermediate", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        using var signed = request.Create(root, DateTimeOffset.UtcNow.AddMonths(-6), DateTimeOffset.UtcNow.AddMonths(6), [4]);
        return signed.CopyWithPrivateKey(key);
    }

    // Reloaded from PKCS#12, as the class's own server certificate is, so the platform can
    // use its key in a handshake.
    private static X509Certificate2 CreateServerLeaf(X509Certificate2 issuer, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(CertificateHost);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        using var signed = request.Create(issuer, notBefore, notAfter, [5]);
        using var withKey = signed.CopyWithPrivateKey(key);
        return Curl.Testing.TestServerCertificateKeys.Persist(withKey);
    }

    private async Task<(ConnectResult Result, bool PlaintextDisposed)> HandshakeWithServerCertificateAsync(
        SslStreamTlsProvider provider,
        X509Certificate2 serverCertificate,
        string targetHost = CertificateHost)
    {
        Diagnostics.Arrange("server certificate", $"{serverCertificate.Subject} {serverCertificate.Thumbprint}, issued by {serverCertificate.Issuer}");
        Diagnostics.Arrange("target host", targetHost);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = serverCertificate });
            _ = await sslStream.ReadAtLeastAsync(new byte[1], 1, throwOnEndOfStream: false);
        });

        ConnectResult result;
        using (Diagnostics.Phase("handshake"))
        {
            result = await provider.AuthenticateAsClientAsync(
                new StreamConnection(client, ServerEndPoint), targetHost, CancellationToken.None);
        }

        ActResult(result);
        var plaintextDisposed = client.IsDisposed;
        if (plaintextDisposed)
        {
            await IgnoreFailureAsync(serverTask);
        }

        return (result, plaintextDisposed);
    }
}
