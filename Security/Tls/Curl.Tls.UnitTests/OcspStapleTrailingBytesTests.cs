using System.Text;
using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Checks what <see cref="OcspStapleVerifier" /> makes of an OCSP response with bytes after it: only the first response counts, so
/// what follows neither spoils a good one nor saves another. Each outcome is the one measured with curl 8.24.0 for
/// <c>--cert-status</c> and with the Schannel build of curl 8.23.0 for its revocation check (ADR-1894).
/// </summary>
[TestClass]
public sealed class OcspStapleTrailingBytesTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Null = [0x05, 0x00];

    /// <summary>The bytes that follow the response.</summary>
    public enum Following
    {
        Zeros,
        Text,
        OneByteThatStartsNoValue,
        AnotherResponse,
    }

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Following.Zeros, false)]
    [DataRow(Following.Text, false)]
    [DataRow(Following.OneByteThatStartsNoValue, false)]
    [DataRow(Following.AnotherResponse, false)]
    [DataRow(Following.Zeros, true)]
    [DataRow(Following.Text, true)]
    [DataRow(Following.OneByteThatStartsNoValue, true)]
    [DataRow(Following.AnotherResponse, true)]
    public void AGoodResponseStaysGoodWhateverFollowsIt(Following following, bool forSchannel)
    {
        using OcspTestPki pki = new();
        OcspResponseBuilder good = pki.Response(Now);

        AssertStatus(OcspStapleStatus.Good, pki, [.. good.Build(), .. BytesOf(following, Revoked(good))], forSchannel);
    }

    [TestMethod]
    [DataRow(Following.Zeros, false)]
    [DataRow(Following.AnotherResponse, false)]
    [DataRow(Following.Zeros, true)]
    [DataRow(Following.AnotherResponse, true)]
    public void ARevokedResponseStaysRevokedWhateverFollowsIt(Following following, bool forSchannel)
    {
        using OcspTestPki pki = new();
        OcspResponseBuilder good = pki.Response(Now);

        AssertStatus(OcspStapleStatus.Revoked, pki, [.. Revoked(good).Build(), .. BytesOf(following, good)], forSchannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AResponseThatDoesNotPassIsNotSavedByAGoodOneAfterIt(bool forSchannel)
    {
        using OcspTestPki pki = new();
        OcspResponseBuilder good = pki.Response(Now);
        (OcspStapleStatus Expected, OcspResponseBuilder First)[] cases =
        [
            (OcspStapleStatus.Unknown, good with { CertStatus = OcspStapleStatus.Unknown }),
            (OcspStapleStatus.Expired, good with { NextUpdateOffset = TimeSpan.FromMinutes(-10) }),
            (OcspStapleStatus.SignatureInvalid, good with { CorruptSignature = true }),
            (OcspStapleStatus.CertificateNotFound, good with { SerialNumber = [9, 9] }),
            (OcspStapleStatus.Unsuccessful, good with { ResponseStatus = 3, OmitResponseBytes = true }),
        ];

        foreach ((OcspStapleStatus expected, OcspResponseBuilder first) in cases)
        {
            AssertStatus(expected, pki, [.. first.Build(), .. good.Build()], forSchannel);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BytesAfterTheBasicResponseDoNotCountEither(bool forSchannel)
    {
        using OcspTestPki pki = new();
        OcspResponseBuilder good = pki.Response(Now);

        AssertStatus(OcspStapleStatus.Good, pki, (good with { AfterBasicResponse = [0, 0] }).Build(), forSchannel);
        AssertStatus(OcspStapleStatus.Revoked, pki, (Revoked(good) with { AfterBasicResponse = [0, 0] }).Build(), forSchannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnExtraFieldInsideTheResponseIsMalformed(bool forSchannel)
    {
        using OcspTestPki pki = new();
        OcspResponseBuilder good = pki.Response(Now);

        AssertStatus(OcspStapleStatus.Malformed, pki, (good with { ExtraFieldOfResponse = Null }).Build(), forSchannel);
        AssertStatus(OcspStapleStatus.Malformed, pki, (good with { ExtraFieldOfBasicResponse = Null }).Build(), forSchannel);
    }

    private static OcspResponseBuilder Revoked(OcspResponseBuilder good) =>
        good with { CertStatus = OcspStapleStatus.Revoked, RevocationReason = 1 };

    private static byte[] BytesOf(Following following, OcspResponseBuilder another) => following switch
    {
        Following.Zeros => [0, 0],
        Following.Text => Encoding.ASCII.GetBytes("trailing"),
        Following.OneByteThatStartsNoValue => [0xff],
        _ => another.Build(),
    };

    private void AssertStatus(OcspStapleStatus expected, OcspTestPki pki, byte[] response, bool forSchannel)
    {
        Diagnostics.Bytes("response", response);
        OcspStapleStatus status = forSchannel
            ? OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status
            : OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("status", expected, status);
        Assert.AreEqual(expected, status);
    }
}
