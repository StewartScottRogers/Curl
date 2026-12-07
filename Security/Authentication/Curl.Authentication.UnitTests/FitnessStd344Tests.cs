using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins fitness finding STD-344 (BL-6499): curl's GSS-API build writes a failed Negotiate
/// context's line with <c>infof</c>, so <c>-f --negotiate -u :</c> without Kerberos credentials
/// ends <c>The requested URL returned error: 401</c> and the line stays a <c>-v</c> line; only
/// the SSPI build's line, written with <c>failf</c>, is the transfer's error message.
/// </summary>
[TestClass]
public sealed class FitnessStd344Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(SecurityContextStatus.NoCredentials)]
    [DataRow(SecurityContextStatus.NoMechanism)]
    [DataRow(SecurityContextStatus.Refused)]
    [DataRow(SecurityContextStatus.MalformedToken)]
    public void GssApiFailureLine_IsNotAnErrorBufferLine(SecurityContextStatus status)
    {
        string line = NegotiateFailureLines.For(status, wordsAsSspi: false);
        Diagnostics.Arrange("gss-api line", line);

        string? errorMessage = NegotiateErrorBufferLine.FirstOf([line]);

        Diagnostics.Assert("error message", null, errorMessage);
        Assert.IsNull(errorMessage);
    }

    [TestMethod]
    [DataRow(SecurityContextStatus.NoCredentials)]
    [DataRow(SecurityContextStatus.NoMechanism)]
    [DataRow(SecurityContextStatus.Refused)]
    [DataRow(SecurityContextStatus.MalformedToken)]
    public void SspiFailureLine_IsTheErrorBufferLine(SecurityContextStatus status)
    {
        string line = NegotiateFailureLines.For(status, wordsAsSspi: true);
        Diagnostics.Arrange("sspi line", line);

        string? errorMessage = NegotiateErrorBufferLine.FirstOf([line]);

        Diagnostics.Assert("error message", line, errorMessage);
        Assert.AreEqual(line, errorMessage);
    }
}
