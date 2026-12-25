using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>Sigstore client specification section 4.3: the signing certificate must carry a trusted log's timestamp (RFC 6962 section 3.2).</summary>
[TestClass]
public sealed class CertificateLoggingTests
{
    private const string NotLogged = "the bundle's certificate carries no signed certificate timestamp by a trusted certificate transparency log";

    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("artifact");

    private readonly SigstoreFixture fulcio = new();

    private readonly CertificateLogFixture log = new();

    private readonly CertificateLogFixture otherLog = new();

    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [TestCleanup]
    public void CleanUp()
    {
        fulcio.Dispose();
        log.Dispose();
        otherLog.Dispose();
        signer.Dispose();
    }

    [TestMethod]
    public void FailureOf_ATimestampByATrustedLog_Verifies()
    {
        using var certificate = Issue(unlogged => CertificateLogFixture.Extension(log.Timestamp(unlogged, fulcio.Root)));

        Assert.IsNull(Failure(certificate, log.Trusted));
        Assert.IsNull(Failure(certificate, otherLog.Trusted, log.Trusted));
    }

    [TestMethod]
    public void FailureOf_OneTimestampOfTwoByATrustedLog_Verifies()
    {
        using var certificate = Issue(unlogged => CertificateLogFixture.Extension(otherLog.Timestamp(unlogged, fulcio.Root), log.Timestamp(unlogged, fulcio.Root)));

        Assert.IsNull(Failure(certificate, log.Trusted));
    }

    [TestMethod]
    public void FailureOf_NoTimestamp_FailsUnlessTheTrustedRootListsNoLog()
    {
        using var certificate = Issue(null);

        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted));
        Assert.IsNull(Failure(certificate));
    }

    [TestMethod]
    public void FailureOf_ATimestampByAnUnknownLog_Fails()
    {
        using var certificate = Issue(unlogged => CertificateLogFixture.Extension(otherLog.Timestamp(unlogged, fulcio.Root)));

        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted));
        Assert.AreEqual(NotLogged, Failure(certificate), "a trusted root without a log does not make an unknown one trusted");
        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted with { LogId = otherLog.LogId }), "the named log's ID with another key");
    }

    [TestMethod]
    public void FailureOf_ATimestampOfAnotherCertificateOrIssuer_Fails()
    {
        using SigstoreFixture otherFulcio = new();
        using var other = fulcio.Issue(signer, names => names.AddEmailAddress("other@example.com"));
        using var ofAnother = Issue(_ => CertificateLogFixture.Extension(log.Timestamp(other, fulcio.Root)));
        using var byAnother = Issue(unlogged => CertificateLogFixture.Extension(log.Timestamp(unlogged, otherFulcio.Root)));

        Assert.AreEqual(NotLogged, Failure(ofAnother, log.Trusted));
        Assert.AreEqual(NotLogged, Failure(byAnother, log.Trusted));
    }

    [TestMethod]
    public void FailureOf_ATimestampWhenTheLogsKeyWasNotInUse_Fails()
    {
        var time = SigstoreFixture.IssuedAt;
        using var certificate = Issue(unlogged => CertificateLogFixture.Extension(log.Timestamp(unlogged, fulcio.Root)));
        using var endless = Issue(unlogged => CertificateLogFixture.Extension(log.Timestamp(unlogged, fulcio.Root, ulong.MaxValue)));

        Assert.IsNull(Failure(certificate, log.Trusted with { ValidFor = new(time, time) }), "both ends are included");
        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted with { ValidFor = new(time.AddSeconds(1), DateTimeOffset.MaxValue) }));
        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted with { ValidFor = new(DateTimeOffset.MinValue, time.AddSeconds(-1)) }));
        Assert.AreEqual(NotLogged, Failure(endless, log.Trusted with { ValidFor = new(DateTimeOffset.MinValue, time) }), "a time .NET cannot hold");
    }

    [TestMethod]
    [DataRow(new byte[] { 0, 9, 1 }, DisplayName = "a list shorter than it says")]
    [DataRow(new byte[] { 0, 0 }, DisplayName = "an empty list")]
    public void FailureOf_AMalformedOrEmptyList_Fails(byte[] list)
    {
        using var certificate = Issue(_ => CertificateLogFixture.ExtensionOf(list));

        Assert.AreEqual(NotLogged, Failure(certificate, log.Trusted));
    }

    private X509Certificate2 Issue(Func<X509Certificate2, X509Extension>? logging) => fulcio.Issue(signer, logging: logging);

    private string? Failure(X509Certificate2 certificate, params CertificateLogKey[] logs)
    {
        var bundle = SigstoreBundle.Parse(Encoding.UTF8.GetBytes(fulcio.Bundle(certificate, Artifact, SigstoreFixture.Sign(signer, Artifact))))!;
        return SigstoreVerification.FailureOf(Artifact, bundle, fulcio.TrustedRoot with { CertificateLogs = logs }, SigstoreFixture.Email, null);
    }
}
