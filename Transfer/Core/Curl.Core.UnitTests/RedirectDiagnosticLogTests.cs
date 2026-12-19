using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Core;

/// <summary>
/// Pins how <see cref="RedirectDiagnosticLog" /> takes a password out of a redirect target before
/// logging it (ADR-0222, decision 7; BL-921).
/// </summary>
[TestClass]
public sealed class RedirectDiagnosticLogTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("http://user:s3cret@host/p?q#f", "http://host/p?q#f")]
    [DataRow("http://user:s3cret@host", "http://host")]
    [DataRow("user:s3cret@host/p", "host/p")]
    [DataRow("http://host/p@q", "http://host/p@q")]
    [DataRow("http://a@b:c@host:80/", "http://host:80/")]
    public void WithoutUserInformation_Url_DropsTheUserInformationOfTheAuthorityOnly(string url, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("url", url);

        string logged = RedirectDiagnosticLog.WithoutUserInformation(url);

        diagnostics.Act("logged", logged);
        diagnostics.Diff("logged", expected, logged);
        diagnostics.Assert("logged", expected, logged);
        Assert.AreEqual(expected, logged);
    }

    [TestMethod]
    public void Followed_TargetWithCredentialQuery_LogsTheQueryValueRedacted()
    {
        RecordingDiagnosticLog log = new(DiagnosticLogLevel.Info);

        new RedirectDiagnosticLog(log).Followed(302, "https://u:p@h/k9?access_token=REL_AT_SECRET&a=1", false, false);

        CollectionAssert.AreEqual(
            new[] { (DiagnosticLogLevel.Info, DiagnosticLogComponents.Redirect, "following 302 to https://h/k9?access_token=REDACTED&a=1, method kept") },
            log.Lines);
    }

    [TestMethod]
    public void Followed_TargetWithKeyCodeAndSeparatorVariants_LogsEveryCredentialValueRedacted()
    {
        RecordingDiagnosticLog log = new(DiagnosticLogLevel.Info);

        new RedirectDiagnosticLog(log).Followed(302, "/k9?key=KEYSECRET&code=CODESECRET&access_token=ATSECRET&Access-Token=D", false, false);

        CollectionAssert.AreEqual(
            new[] { (DiagnosticLogLevel.Info, DiagnosticLogComponents.Redirect, "following 302 to /k9?key=REDACTED&code=REDACTED&access_token=REDACTED&Access-Token=REDACTED, method kept") },
            log.Lines);
    }
}
