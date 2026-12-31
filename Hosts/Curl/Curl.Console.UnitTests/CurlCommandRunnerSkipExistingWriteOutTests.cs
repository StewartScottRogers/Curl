using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-7684: what <c>-w</c> prints of a transfer <c>--skip-existing</c> skips, as curl 8.24.0 does (measured
/// 2026-12-30): no <c>%{scheme}</c> or <c>%{referer}</c>; <c>%{method}</c> is <c>-X</c>'s text, else <c>HEAD</c>
/// for <c>-I</c> and <c>GET</c> otherwise; and no <c>%{url_effective}</c> for a URL typed without a scheme.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerSkipExistingWriteOutTests
{
    private const string Url = "http://127.0.0.1:1/p";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestInitialize]
    public void Initialize() => files.ExistingPaths.Add("x.txt");

    [TestMethod]
    [DataRow(new[] { Url }, "GET", DisplayName = "plain")]
    [DataRow(new[] { "-I", Url }, "HEAD", DisplayName = "-I")]
    [DataRow(new[] { "-d", "a=b", Url }, "GET", DisplayName = "-d")]
    [DataRow(new[] { "-F", "a=b", Url }, "GET", DisplayName = "-F")]
    [DataRow(new[] { "-T", "nothere", Url }, "GET", DisplayName = "-T")]
    [DataRow(new[] { "-X", "ZAP", "-I", Url }, "ZAP", DisplayName = "-X and -I")]
    [DataRow(new[] { "-Z", "-d", "a=b", Url }, "GET", DisplayName = "-Z -d")]
    [DataRow(new[] { "-e", "http://r/", Url }, "GET", DisplayName = "-e")]
    public async Task RunAsync_SkipExisting_PrintsNoSchemeOrRefererAndTheMethodNoRequestSet(string[] arguments, string method)
    {
        string output = await RunAsync("%{method} [%{scheme}][%{referer}]", arguments);

        Assert.AreEqual($"{method} [][]", output);
    }

    [TestMethod]
    [DataRow(new[] { "h/p" }, "[]", DisplayName = "no scheme")]
    [DataRow(new[] { "--proto-default", "https", "h/p" }, "[]", DisplayName = "--proto-default")]
    [DataRow(new[] { "-G", "-d", "a=b", "h/p" }, "[]", DisplayName = "-G, no scheme")]
    [DataRow(new[] { "HTTP://H/a/../b" }, "[http://H/b]", DisplayName = "scheme typed")]
    [DataRow(new[] { "http:/h/p" }, "[http://h/p]", DisplayName = "scheme typed with one slash")]
    public async Task RunAsync_SkipExisting_PrintsTheEffectiveUrlOnlyOfAUrlTypedWithAScheme(string[] arguments, string expected)
    {
        string output = await RunAsync("[%{url_effective}]", arguments);

        Assert.AreEqual(expected, output);
    }

    private async Task<string> RunAsync(string format, string[] arguments)
    {
        string[] commandLine = ["-s", "--skip-existing", "-o", "x.txt", "-w", format, .. arguments];
        Diagnostics.Arrange("arguments", string.Join(' ', commandLine));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([])),
                files,
                files,
                standardOutput,
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                outputPaths: files)
            .RunAsync(commandLine);

        string output = Encoding.UTF8.GetString(standardOutput.ToArray());
        Diagnostics.Act("stdout", output);
        Assert.AreEqual(0, exitCode);
        return output;
    }
}
