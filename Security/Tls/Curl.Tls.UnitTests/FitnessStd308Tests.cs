using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Checks that <see cref="OcspStapleVerifier.VerifyForSchannelRevocationCheck" /> takes an answer whose
/// <c>thisUpdate</c> is in the future as CryptoAPI does, while a <c>nextUpdate</c> in the past is still
/// refused, and <see cref="OcspStapleVerifier.Verify" /> keeps OpenSSL's rule (STD-308).
/// </summary>
[TestClass]
public sealed class FitnessStd308Tests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(10, 24, OcspStapleStatus.Good, OcspStapleStatus.Expired)]
    [DataRow(-48, -24, OcspStapleStatus.Expired, OcspStapleStatus.Expired)]
    [DataRow(-1, 24, OcspStapleStatus.Good, OcspStapleStatus.Good)]
    public void VerifyForSchannelRevocationCheck_ThisUpdateInTheFuture_IsTakenButNextUpdateInThePastIsNot(
        int thisUpdateHours, int nextUpdateHours, OcspStapleStatus expectedSchannel, OcspStapleStatus expectedCertStatus)
    {
        using OcspTestPki pki = new();
        byte[] response = (pki.Response(Now) with
        {
            ThisUpdateOffset = TimeSpan.FromHours(thisUpdateHours),
            NextUpdateOffset = TimeSpan.FromHours(nextUpdateHours),
        }).Build();
        Diagnostics.Arrange("thisUpdate and nextUpdate hours from now", $"{thisUpdateHours}, {nextUpdateHours}");

        OcspStapleStatus schannel = OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status;
        OcspStapleStatus certStatus = OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

        Diagnostics.Assert("Schannel status", expectedSchannel, schannel);
        Diagnostics.Assert("--cert-status status", expectedCertStatus, certStatus);
        Assert.AreEqual(expectedSchannel, schannel);
        Assert.AreEqual(expectedCertStatus, certStatus);
    }
}
