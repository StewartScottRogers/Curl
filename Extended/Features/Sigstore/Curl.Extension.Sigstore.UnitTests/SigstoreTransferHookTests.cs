using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class SigstoreTransferHookTests
{
    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("release-1.0.tar.gz contents");

    private readonly string directory = Path.Combine(Path.GetTempPath(), "curl-sigstore-" + Guid.NewGuid().ToString("N"));

    private readonly SigstoreFixture fulcio = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [TestInitialize]
    public void CreateDirectory() => Directory.CreateDirectory(directory);

    [TestCleanup]
    public void CleanUp()
    {
        Directory.Delete(directory, recursive: true);
        fulcio.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    public async Task ExecuteAsync_ABundleThatVerifies_WritesTheBodyAndHeaders_CosignVerifyBlob()
    {
        var context = Context();

        var result = await Hook(ValidBundle()).ExecuteAsync(context, Serve(Artifact));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Artifact, Bytes(context.Output));
        Assert.AreEqual("HTTP/1.1 200 OK\r\n\r\n", Encoding.ASCII.GetString(Bytes(context.HeaderOutput!)));
    }

    [TestMethod]
    public async Task ExecuteAsync_ADownloadThatDiffers_FailsWith60AndWritesNoBody_BundleMessageDigest()
    {
        var context = Context();

        var result = await Hook(ValidBundle()).ExecuteAsync(context, Serve(Encoding.ASCII.GetBytes("tampered")));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "SHA-2 digest");
        Assert.AreEqual(0, context.Output.Length);
    }

    // EXT-303 (BL-7463, ADR-2004): the whole signed file as the answer to a range would be appended to an unverified prefix.
    [TestMethod]
    [DataRow(1L)]
    [DataRow(1000L)]
    public async Task ExecuteAsync_TheTransferResumesPastOffsetZero_FailsWith2BeforeTransferring(long offset)
    {
        var context = Context(resumeFrom: offset);

        var result = await Hook(ValidBundle()).ExecuteAsync(context, NoServer);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual("--sigstore-bundle cannot verify a resumed download (-C): the hook sees only the bytes received, not the file prefix the signature also covers", result.ErrorMessage);
        Assert.AreEqual(0, context.Output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheTransferResumesFromOffsetZero_VerifiesTheWholeBody()
    {
        var context = Context(resumeFrom: 0);

        var result = await Hook(ValidBundle()).ExecuteAsync(context, Serve(Artifact));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Artifact, Bytes(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherIdentityExpected_FailsWith60()
    {
        var result = await Hook(ValidBundle(), identity: "someone@example.com").ExecuteAsync(Context(), Serve(Artifact));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "someone@example.com");
    }

    [TestMethod]
    public async Task ExecuteAsync_TheTransferFails_ReturnsItsResultAndWritesNothing()
    {
        var context = Context();

        var result = await Hook(ValidBundle()).ExecuteAsync(context, _ => ValueTask.FromResult(TransferResult.Failure(CurlExitCode.ReadError, "no")));

        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode);
        Assert.AreEqual(0, context.Output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoIdentityOrNoRoot_FailsWith2BeforeTransferring()
    {
        var bundle = ValidBundle();

        var noIdentity = await new SigstoreTransferHook(new(bundle, null, null, RootFile())).ExecuteAsync(Context(), NoServer);
        var noRoot = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, null)).ExecuteAsync(Context(), NoServer);

        Assert.AreEqual((CurlExitCode.FailedInit, CurlExitCode.FailedInit), (noIdentity.ExitCode, noRoot.ExitCode));
    }

    [TestMethod]
    [DataRow("me@example.com", null, null, "--sigstore-identity")]
    [DataRow(null, "root.pem", null, "--sigstore-root")]
    [DataRow(null, null, "https://issuer", "--sigstore-issuer")]
    [DataRow("me@example.com", "root.pem", "https://issuer", "--sigstore-identity, --sigstore-root, --sigstore-issuer")]
    public async Task ExecuteAsync_ACompanionWithoutTheBundle_FailsWith2NamingTheBundleBeforeTransferring(string? identity, string? root, string? issuer, string named)
    {
        var result = await new SigstoreTransferHook(new(null, identity, issuer, root)).ExecuteAsync(Context(), NoServer);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual(named + " needs --sigstore-bundle", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnreadableOrMalformedBundle_FailsWith26BeforeTransferring()
    {
        var missing = await Hook(Path.Combine(directory, "missing.sigstore.json")).ExecuteAsync(Context(), NoServer);
        var malformed = await Hook(Write("bad.sigstore.json", "{\"mediaType\": 1}")).ExecuteAsync(Context(), NoServer);

        Assert.AreEqual((CurlExitCode.ReadError, CurlExitCode.ReadError), (missing.ExitCode, malformed.ExitCode));
    }

    [TestMethod]
    public async Task ExecuteAsync_ARootFileBesideATrustedRoot_TakesTheCertificateAuthoritiesFromTheRootFile()
    {
        using SigstoreFixture other = new();
        var bundle = ValidBundle();

        var ownRoot = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, RootFile(), TrustedRootFile())).ExecuteAsync(Context(), Serve(Artifact));
        var otherRoot = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, Write("other.pem", SigstoreFixture.RootPem(other.Root)), TrustedRootFile())).ExecuteAsync(Context(), Serve(Artifact));

        Assert.AreEqual((CurlExitCode.Ok, CurlExitCode.PeerFailedVerification), (ownRoot.ExitCode, otherRoot.ExitCode));
        StringAssert.Contains(otherRoot.ErrorMessage, "chain");
    }

    [TestMethod]
    public async Task ExecuteAsync_OnlyARootFileAndALogThatIsNotThePublicOne_FailsWith60OnTheUnprovenTime_Ext239()
    {
        var context = Context();

        var result = await new SigstoreTransferHook(new(ValidBundle(), SigstoreFixture.Email, null, RootFile())).ExecuteAsync(context, Serve(Artifact));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "--sigstore-bundle: the bundle does not prove when it was signed");
        Assert.AreEqual(0, context.Output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ATrustedRootMissingOrMalformed_FailsWith26BeforeTransferring()
    {
        var bundle = ValidBundle();
        var missingPath = Path.Combine(directory, "missing.json");

        var missing = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, null, missingPath)).ExecuteAsync(Context(), NoServer);
        var malformed = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, null, Write("malformed.json", "{}"))).ExecuteAsync(Context(), NoServer);

        Assert.AreEqual((CurlExitCode.ReadError, CurlExitCode.ReadError), (missing.ExitCode, malformed.ExitCode));
        Assert.AreEqual($"--sigstore-trusted-root: {missingPath} is not a readable Sigstore trusted root", missing.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARootFileWithoutCertificatesOrMissing_FailsWith26BeforeTransferring()
    {
        var bundle = ValidBundle();

        var empty = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, Write("empty.pem", "no certificates"))).ExecuteAsync(Context(), NoServer);
        var missing = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, Path.Combine(directory, "missing.pem"))).ExecuteAsync(Context(), NoServer);
        var corrupt = await new SigstoreTransferHook(new(bundle, SigstoreFixture.Email, null, Write("corrupt.pem", "-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----\n"))).ExecuteAsync(Context(), NoServer);

        Assert.AreEqual(CurlExitCode.ReadError, empty.ExitCode);
        Assert.AreEqual(CurlExitCode.ReadError, missing.ExitCode);
        Assert.AreEqual(CurlExitCode.ReadError, corrupt.ExitCode);
        StringAssert.Contains(empty.ErrorMessage, "--sigstore-root");
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowingRedirects_VerifiesOnlyTheFinalBody()
    {
        var context = Context(new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true });
        var hook = Hook(ValidBundle());

        var first = await hook.ExecuteAsync(context, Hop(Encoding.ASCII.GetBytes("redirect page"), redirect: true));
        var second = await hook.ExecuteAsync(context, Hop(Artifact, redirect: false));

        Assert.IsTrue(first.IsSuccess);
        Assert.IsTrue(second.IsSuccess);
        CollectionAssert.AreEqual(Artifact, Bytes(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowingRedirectsAndTheFinalBodyDiffers_FailsWith60()
    {
        var context = Context(new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true });
        var hook = Hook(ValidBundle());

        await hook.ExecuteAsync(context, Hop(Artifact, redirect: true));
        var second = await hook.ExecuteAsync(context, Hop(Encoding.ASCII.GetBytes("tampered"), redirect: false));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, second.ExitCode);
        Assert.AreEqual(0, context.Output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectNotFollowed_VerifiesTheRedirectsBody()
    {
        var result = await Hook(ValidBundle()).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions()), Hop(Encoding.ASCII.GetBytes("redirect page"), redirect: true));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectLimitReached_VerifiesTheRedirectsBody()
    {
        var http = new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true, MaxRedirects = 1, RedirectsFollowed = 1 };

        var result = await Hook(ValidBundle()).ExecuteAsync(Context(http), Hop(Encoding.ASCII.GetBytes("redirect page"), redirect: true));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoRedirectLimit_StillSkipsTheRedirect()
    {
        var http = new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true, MaxRedirects = -1, RedirectsFollowed = 100 };

        var result = await Hook(ValidBundle()).ExecuteAsync(Context(http), Hop(Encoding.ASCII.GetBytes("redirect page"), redirect: true));

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowingRedirectsButTheResponseHasNoReport_VerifiesTheBody()
    {
        var result = await Hook(ValidBundle()).ExecuteAsync(Context(new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true }), Serve(Encoding.ASCII.GetBytes("tampered")));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    private static Func<ITransferContext, ValueTask<TransferResult>> Hop(byte[] body, bool redirect) => async context =>
    {
        await context.Output.WriteAsync(body);
        var report = redirect
            ? new TransferReport { ResponseCode = 302, RedirectUrl = "https://example.com/next" }
            : new TransferReport { ResponseCode = 200 };
        return TransferResult.Success(body.Length) with { Report = report };
    };

    [TestMethod]
    public async Task ExecuteAsync_ABundleSignedWithAManagedKey_VerifiesOnlyWithThatKey_CosignVerifyBlobKey()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var bundle = Write("artifact.sigstore.json", fulcio.KeyBundle(signer.ExportSubjectPublicKeyInfo(), Artifact, SigstoreFixture.Sign(signer, Artifact)));
        var context = Context();
        var tampered = Context();

        var good = await KeyHook(bundle, signer.ExportSubjectPublicKeyInfoPem()).ExecuteAsync(context, Serve(Artifact));
        var wrongKey = await KeyHook(bundle, other.ExportSubjectPublicKeyInfoPem()).ExecuteAsync(tampered, Serve(Artifact));
        var unnamed = await Hook(bundle).ExecuteAsync(tampered, Serve(Artifact));

        Assert.AreEqual(CurlExitCode.Ok, good.ExitCode);
        CollectionAssert.AreEqual(Artifact, Bytes(context.Output));
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "--sigstore-bundle: the bundle's signature does not verify with the key of --sigstore-key"), (wrongKey.ExitCode, wrongKey.ErrorMessage));
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, "--sigstore-bundle: the bundle is signed with a managed key, and --sigstore-key does not name it"), (unnamed.ExitCode, unnamed.ErrorMessage));
        Assert.AreEqual(0, tampered.Output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnreadableKeyFile_FailsWith26BeforeTransferring()
    {
        var bundle = ValidBundle();
        var missing = Path.Combine(directory, "missing.pub");

        var noFile = await new SigstoreTransferHook(new(bundle, null, null, null, KeyPath: missing)).ExecuteAsync(Context(), NoServer);
        var noKey = await KeyHook(bundle, "not a key").ExecuteAsync(Context(), NoServer);

        Assert.AreEqual((CurlExitCode.ReadError, $"--sigstore-key: {missing} holds no readable PEM public key of a supported kind"), (noFile.ExitCode, noFile.ErrorMessage));
        Assert.AreEqual(CurlExitCode.ReadError, noKey.ExitCode);
    }

    private SigstoreTransferHook KeyHook(string bundlePath, string pem) => new(new(bundlePath, null, null, null, TrustedRootFile(), Write("key.pub", pem)));

    private string ValidBundle()
    {
        using var certificate = fulcio.Issue(signer);
        return Write("artifact.sigstore.json", fulcio.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact)));
    }

    private SigstoreTransferHook Hook(string bundlePath, string identity = SigstoreFixture.Email) =>
        new(new(bundlePath, identity, SigstoreFixture.Issuer, null, TrustedRootFile()));

    private string TrustedRootFile() => Write("trusted_root.json", fulcio.TrustedRootJson);

    private string RootFile() => Write("fulcio.pem", SigstoreFixture.RootPem(fulcio.Root));

    private string Write(string name, string text)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static Func<ITransferContext, ValueTask<TransferResult>> Serve(byte[] body) => async context =>
    {
        await context.HeaderOutput!.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n"));
        await context.Output.WriteAsync(body);
        return TransferResult.Success(body.Length);
    };

    private static ValueTask<TransferResult> NoServer(ITransferContext context) => throw new AssertFailedException("The server was contacted.");

    private static byte[] Bytes(Stream stream) => ((MemoryStream)stream).ToArray();

    private static TransferContext Context(Curl.Protocol.Abstractions.HttpRequestOptions? http = null, long? resumeFrom = null) => new()
    {
        ResumeFrom = resumeFrom,
        Http = http,
        Url = CurlUrl.Parse("https://example.com/release-1.0.tar.gz"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
    };
}
