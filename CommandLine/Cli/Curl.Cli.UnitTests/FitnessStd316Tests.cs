using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins fitness finding STD-316 (BL-6450): <c>--ssl</c> / <c>--ftp-ssl</c> and <c>--ftp-ssl-control</c>
/// override one another, and the last of them wins, while <c>--ssl-reqd</c> stays sticky. Measured
/// with the System32 curl 8.23.0 against a loopback FTP server that refuses <c>AUTH</c> with 530 and
/// serves a file over EPSV: <c>--ftp-ssl-control --ssl</c> sends <c>AUTH SSL</c>, <c>AUTH TLS</c>, then logs
/// in in plaintext and exits 0, with <c>CURLUSESSL_TRY</c> in <c>--libcurl</c>; <c>--ssl --ftp-ssl-control</c>,
/// <c>--ssl-reqd --ssl</c>, <c>--ssl --ssl-reqd</c>, <c>--ssl-reqd --ftp-ssl-control</c> and
/// <c>--ftp-ssl-control --ssl-reqd</c> each exit 64 without a <c>PASS</c>, with <c>CURLUSESSL_CONTROL</c>
/// for the first and <c>CURLUSESSL_ALL</c> for the rest; <c>--ssl --no-ftp-ssl-control</c> still tries.
/// </summary>
[TestClass]
public sealed class FitnessStd316Tests
{
    private const string Url = "ftp://127.0.0.1:1/f";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("--ftp-ssl-control|--ssl", TransportSecurityLevel.Try, false, "CURLUSESSL_TRY")]
    [DataRow("--ftp-ssl-control|--ftp-ssl", TransportSecurityLevel.Try, false, "CURLUSESSL_TRY")]
    [DataRow("--ftp-ssl-control|--no-ssl|--ssl", TransportSecurityLevel.Try, false, "CURLUSESSL_TRY")]
    [DataRow("--ssl|--ftp-ssl-control", TransportSecurityLevel.Required, true, "CURLUSESSL_CONTROL")]
    [DataRow("--ssl|--no-ftp-ssl-control", TransportSecurityLevel.Try, false, "CURLUSESSL_TRY")]
    [DataRow("--ssl-reqd|--ssl", TransportSecurityLevel.Required, false, "CURLUSESSL_ALL")]
    [DataRow("--ssl|--ssl-reqd", TransportSecurityLevel.Required, false, "CURLUSESSL_ALL")]
    [DataRow("--ssl-reqd|--ftp-ssl-control", TransportSecurityLevel.Required, true, "CURLUSESSL_ALL")]
    [DataRow("--ftp-ssl-control|--ssl-reqd", TransportSecurityLevel.Required, true, "CURLUSESSL_ALL")]
    public void Parse_SslTryAndFtpSslControl_TheLastOfTheTwoWinsAndSslReqdIsSticky(string arguments, TransportSecurityLevel expectedLevel, bool expectedControlOnly, string expectedLibcurlLevel)
    {
        string[] allArguments = [.. arguments.Split('|'), Url];
        Diagnostics.ArrangeArguments(allArguments);
        CommandLineParseResult result = CommandLineParser.Parse(allArguments);
        Diagnostics.ActParse(result);
        Assert.IsTrue(result.IsAccepted);
        string source = LibcurlSourceCode.Generate([(result.Options!, Url)]);

        Diagnostics.Assert("ssl level", expectedLevel, result.Options?.SslLevel);
        Diagnostics.Assert("ftp ssl control only", expectedControlOnly, result.Options?.FtpSslControlOnly);
        Assert.AreEqual(expectedLevel, result.Options!.SslLevel);
        Assert.AreEqual(expectedControlOnly, result.Options!.FtpSslControlOnly);
        StringAssert.Contains(source, $"CURLOPT_USE_SSL, (long){expectedLibcurlLevel});");
    }

    [TestMethod]
    public void Parse_FtpSslControlThenSsl_WarnsThatSslOverridesIt()
    {
        CommandLineParseResult result = CommandLineParser.Parse(["--ftp-ssl-control", "--ssl", Url]);
        Diagnostics.ActParse(result);

        string[] expected = ["Warning: --ssl is an insecure option, consider --ssl-reqd instead", "Warning: --ssl overrides --ftp-ssl-control"];
        CollectionAssert.AreEqual(expected, result.WarningLines.ToArray());
    }
}
