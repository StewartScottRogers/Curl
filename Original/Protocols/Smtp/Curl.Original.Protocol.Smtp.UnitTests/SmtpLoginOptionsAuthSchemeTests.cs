using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>Pins the SASL mechanisms the auth schemes leave SMTP (curl 8.24.0, BL-7465).</summary>
[TestClass]
public sealed class SmtpLoginOptionsAuthSchemeTests
{
    [TestMethod]
    [DataRow(null, HttpAuthSchemes.Digest, "DIGEST-MD5")]
    [DataRow(null, HttpAuthSchemes.Ntlm, "NTLM")]
    [DataRow("AUTH=LOGIN", HttpAuthSchemes.Digest, "LOGIN")]
    public void ReadLoginOptions_UnderAuthSchemes_RequiresTheirMechanism(string? options, HttpAuthSchemes schemes, string required) =>
        Assert.AreEqual(required, SmtpSaslAuthentication.ReadLoginOptions(options, schemes)!.RequiredMechanism);
}
