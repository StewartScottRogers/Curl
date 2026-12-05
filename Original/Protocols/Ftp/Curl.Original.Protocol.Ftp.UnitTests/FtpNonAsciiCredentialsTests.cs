using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins the bytes <c>USER</c> and <c>PASS</c> carry for a non-ASCII user name or password (BL-3855, BL-6416). Measured
/// with curl 8.23.0 (Unicode, Schannel) on Windows, on 2026-12-05: <c>-u é日:ü本</c> sends <c>USER c3 a9 e6 97 a5</c> and
/// <c>PASS c3 bc e6 9c ac</c>, UTF-8, and <c>ftp://u%C3%A9:p%E2%82%AC%FF@127.0.0.1/f.txt</c> sends the percent-decoded
/// bytes. The engine holds each credential as UTF-8 keeping every byte (ADR-0022, ADR-1542), on every platform.
/// </summary>
[TestClass]
public sealed class FtpNonAsciiCredentialsTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string Url = "ftp://127.0.0.1:41855/f.txt";

    private const string Replies = "220 Recorder ready\r\n331 Password required\r\n530 Login incorrect\r\n";

    private const string ExpectedSent = "USER uÃ©\r\nPASS pâ\u0082¬ÿ\r\n";

    [TestMethod]
    public async Task ExecuteAsync_PercentEncodedUtf8Credentials_SendsTheDecodedBytes() =>
        // The engine holds a percent-decoded URL credential as UTF-8, an invalid byte as U+DC00 + byte.
        await AssertSentAsync("ué", "p€\uDCFF", ExpectedSent);

    [TestMethod]
    [DataRow("ué", "uÃ©", DisplayName = "é is two UTF-8 bytes")]
    [DataRow("😀", "ð\u009F\u0098\u0080", DisplayName = "a surrogate pair is four UTF-8 bytes")]
    [DataRow("é日", "Ã©æ\u0097¥", DisplayName = "a CJK character is three UTF-8 bytes (BL-6416)")]
    [DataRow("anonymous", "anonymous", DisplayName = "ASCII is unchanged")]
    public void CommandTextOfCredential_IsUtf8KeepingEscapedBytes(string credential, string expected) =>
        Assert.AreEqual(expected, FtpSession.CommandTextOfCredential(credential));

    // A lone surrogate cannot sit in an attribute argument: metadata holds its strings as UTF-8.
    [TestMethod]
    public void CommandTextOfCredentialEscapingSurrogate_IsItsByte() =>
        Assert.AreEqual("p\u00E2\u0082\u00AC\u00FF", FtpSession.CommandTextOfCredential("p\u20AC\uDCFF"));

    [TestMethod]
    public void CommandTextOfCredentialLoneHighSurrogate_IsReplacementCharacter() =>
        Assert.AreEqual("a\u00EF\u00BF\u00BDb", FtpSession.CommandTextOfCredential("a\uD800b"));

    private async Task AssertSentAsync(string user, string password, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.ArrangeFtp(Url);
        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            Replies,
            adjust: c => new TransferContext { Url = c.Url, Output = c.Output, Credentials = new NetworkCredential(user, password) });
        diagnostics.ActRun(run);

        diagnostics.DiffSent(expected, run.Sent);
        Assert.AreEqual(expected, run.Sent);
        Assert.AreEqual(CurlExitCode.LoginDenied, run.Result.ExitCode);
    }
}
