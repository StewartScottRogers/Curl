using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="NegotiateErrorBufferLine" />: only an SSPI <c>failf</c> line is an error
/// message; a GSS-API <c>infof</c> line is not (BL-6499).
/// </summary>
[TestClass]
public sealed class NegotiateErrorBufferLineTests
{
    private const string Sspi = "InitializeSecurityContext failed: SEC_E_NO_CREDENTIALS (0x8009030e) - No credentials are available in the security package";

    private const string GssApi = "gss_init_sec_context() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate. ";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void FirstOf_AGssApiLine_IsNone()
    {
        Diagnostics.Arrange("lines", GssApi);

        string? line = NegotiateErrorBufferLine.FirstOf([GssApi]);

        Diagnostics.Assert("line", null, line);
        Assert.IsNull(line);
    }

    [TestMethod]
    public void FirstOf_NoLines_IsNone()
    {
        Assert.IsNull(NegotiateErrorBufferLine.FirstOf([]));
    }

    [TestMethod]
    public void FirstOf_AnInfoLineThenTwoSspiLines_IsTheFirstSspiLine()
    {
        Diagnostics.Arrange("lines", "info, sspi, sspi 2");

        string? line = NegotiateErrorBufferLine.FirstOf(["info", Sspi, Sspi + "2"]);

        Diagnostics.Assert("line", Sspi, line);
        Assert.AreEqual(Sspi, line);
    }

    [TestMethod]
    public void FirstOf_NullLines_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NegotiateErrorBufferLine.FirstOf(null!));
    }
}
