using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-403 (BL-6614): on the hand-built TLS route the Schannel build's
/// <c>--ssl-auto-client-cert</c> presented the personal store's first qualifying certificate to a
/// server whose CertificateRequest named only authorities it does not chain to. It now chooses at
/// the request, as Schannel's automatic credential does: the first certificate whose issuer is named,
/// none when no certificate is, and the first of all when the request names no authority. The store
/// is a <see cref="FakeClientCertificateStore" />, never the real one.
/// </summary>
[TestClass]
public sealed class FitnessStd403Tests
{
    private const string CertificateHost = "localhost";

    private const bool SchannelBuild = true;

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    private static X509Certificate2 s_authority = null!;

    private static X509Certificate2 s_personal = null!;

    private static X509Certificate2 s_issuedByAuthority = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        using var authorityKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var authorityRequest = new CertificateRequest("CN=Curl STD-403 Test CA", authorityKey, HashAlgorithmName.SHA256);
        authorityRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: true, hasPathLengthConstraint: false, pathLengthConstraint: 0, critical: true));
        s_authority = authorityRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_personal = SelfSigned("CN=Curl STD-403 Personal");
        using var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var issued = new CertificateRequest("CN=Curl STD-403 Client", leafKey, HashAlgorithmName.SHA256)
            .Create(s_authority, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(12), [1, 2, 3, 4]);
        s_issuedByAuthority = issued.CopyWithPrivateKey(leafKey);
    }

    [ClassCleanup]
    public static void DisposeCertificates()
    {
        s_authority.Dispose();
        s_personal.Dispose();
        s_issuedByAuthority.Dispose();
    }

    [TestMethod]
    public void ChooseFor_ARequestNamingAnAuthority_ChoosesTheCertificateItIssued()
    {
        using var choice = new AutomaticClientCertificateChoice([Copy(s_personal), Copy(s_issuedByAuthority)]);
        Diagnostics.Arrange("store", "personal (self-signed), then one issued by the test CA");
        Diagnostics.Arrange("request names", s_authority.Subject);

        var chosen = choice.ChooseFor([s_authority.SubjectName.RawData]);

        Diagnostics.Diff("chosen certificate", s_issuedByAuthority.RawData, chosen?.CertificateChain[0]);
        Assert.IsNotNull(chosen);
        CollectionAssert.AreEqual(s_issuedByAuthority.RawData, chosen.CertificateChain[0]);
    }

    [TestMethod]
    public void ChooseFor_ARequestNamingAnUnrelatedAuthority_ChoosesNothing()
    {
        using var choice = new AutomaticClientCertificateChoice([Copy(s_personal)]);
        using var unrelated = SelfSigned("CN=Curl STD-403 Unrelated CA");
        Diagnostics.Arrange("store", "personal (self-signed) only");
        Diagnostics.Arrange("request names", unrelated.Subject);

        var chosen = choice.ChooseFor([unrelated.SubjectName.RawData, [0x01]]);

        Diagnostics.Assert("chosen certificate", null, chosen);
        Assert.IsNull(chosen);
    }

    [TestMethod]
    public void ChooseFor_ARequestNamingNoAuthority_ChoosesTheFirstCertificate()
    {
        using var choice = new AutomaticClientCertificateChoice([Copy(s_personal), Copy(s_issuedByAuthority)]);
        Diagnostics.Arrange("request names", "no authority");

        var chosen = choice.ChooseFor([]);

        Diagnostics.Diff("chosen certificate", s_personal.RawData, chosen?.CertificateChain[0]);
        Assert.IsNotNull(chosen);
        CollectionAssert.AreEqual(s_personal.RawData, chosen.CertificateChain[0]);
    }

    [TestMethod]
    public void Dispose_DisposesEveryCertificateItHolds()
    {
        var first = Copy(s_personal);
        var second = Copy(s_issuedByAuthority);
        var choice = new AutomaticClientCertificateChoice([first, second]);

        choice.Dispose();

        Diagnostics.Assert("first certificate's handle", IntPtr.Zero, first.Handle);
        Assert.AreEqual(IntPtr.Zero, first.Handle);
        Assert.AreEqual(IntPtr.Zero, second.Handle);
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "Schannel build, request names an unrelated CA: no certificate")]
    [DataRow(false, true, DisplayName = "Schannel build, request names no CA: the personal certificate")]
    public async Task AuthenticateAsClientAsync_SchannelBuildWithAutoClientCertificate_PresentsOnlyACertificateTheRequestAccepts(bool namesAnAuthority, bool expectsTheCertificate)
    {
        using var pki = new OcspTestPki();
        using var unrelated = SelfSigned("CN=Curl STD-403 Unrelated CA");
        var store = new FakeClientCertificateStore { Certificates = [Copy(s_personal)] };
        var testServer = new Tls13TestServer(pki.LeafCredential)
        {
            RequestClientCertificate = true,
            CertificateRequestExtensions = namesAnAuthority ? [CertificateAuthoritiesExtension.Encode([unrelated.SubjectName.RawData])] : [],
        };
        var provider = new HandBuiltTlsProvider(
            new TlsClientOptions(Insecure: true, AutoClientCertificate: true), SchannelBuild, TimeProvider.System, store, SystemTlsRandomSource.Instance);
        Diagnostics.Arrange("build", "Schannel");
        Diagnostics.Arrange("store", "one personal certificate, not issued by the named CA");
        Diagnostics.Arrange("certificate_authorities", namesAnAuthority ? unrelated.Subject : "absent");

        var result = await HandshakeAsync(provider, testServer);

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Act("client certificates the server saw", testServer.ClientCertificates.Count);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Diagnostics.Assert("certificate presented", expectsTheCertificate, testServer.ClientCertificates.Count == 1);
        Assert.AreEqual(expectsTheCertificate, testServer.ClientCertificates.Count == 1);
        if (expectsTheCertificate)
        {
            CollectionAssert.AreEqual(s_personal.RawData, testServer.ClientCertificates[0]);
        }

        await result.Connection!.DisposeAsync();
    }

    private static X509Certificate2 SelfSigned(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new CertificateRequest(subject, key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    // Each holder disposes its own copy, as the store hands out certificates the caller owns.
    private static X509Certificate2 Copy(X509Certificate2 certificate)
    {
        using var key = certificate.GetECDsaPrivateKey()!;
        using var publicOnly = X509CertificateLoader.LoadCertificate(certificate.RawData);
        return publicOnly.CopyWithPrivateKey(key);
    }

    private static async Task<ConnectResult> HandshakeAsync(HandBuiltTlsProvider provider, Tls13TestServer testServer)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, testServer).HandshakeAsync());
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);
        await serverTask;
        return result;
    }
}
