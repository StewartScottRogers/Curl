using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>Checks which transfers <c>--ssl-reqd</c> refuses (ADR-1704).</summary>
[TestClass]
public sealed class SslRequiredRefusalTests
{
    [TestMethod]
    [DataRow("redis://h/", "rediss", "Requested SSL level failed: redis:// cannot give the TLS --ssl-reqd requires; use rediss://")]
    [DataRow("mqtt5+ws://h/", null, "Requested SSL level failed: mqtt5+ws:// cannot give the TLS --ssl-reqd requires")]
    public void RefusalOf_CleartextSchemeUnderSslRequired_IsExit64(string url, string? tlsScheme, string message)
    {
        TransferResult? refusal = SslRequiredRefusal.RefusalOf(Context(url, TransportSecurityLevel.Required), tlsScheme);

        Assert.IsNotNull(refusal);
        Assert.AreEqual(CurlExitCode.UseSslFailed, refusal.ExitCode);
        Assert.AreEqual(message, refusal.ErrorMessage);
    }

    [TestMethod]
    [DataRow("REDISS://h/", TransportSecurityLevel.Required)]
    [DataRow("redis://h/", TransportSecurityLevel.Try)]
    [DataRow("redis://h/", TransportSecurityLevel.None)]
    public void RefusalOf_TlsSchemeOrNoRequirement_IsNull(string url, TransportSecurityLevel level) =>
        Assert.IsNull(SslRequiredRefusal.RefusalOf(Context(url, level), "rediss"));

    private static TransferContext Context(string url, TransportSecurityLevel level) =>
        new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), SslLevel = level };
}
