using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Silent;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.UrlErrors;
using static Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams.TransferSurfaceCaseRun;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Memcached;

/// <summary>
/// curl's generic transfer options and URL errors for <c>memcached://</c>: each transfer check runs <c>get k</c> against a
/// stand-in that answers with the value <c>v</c> or with <c>SERVER_ERROR busy</c>. Expected values come from curl
/// 8.22.0's manual page and, for the exit code of an error reply, ADR-1999.
/// </summary>
[TestClass]
public sealed class MemcachedTransferSurfaceCases
{
    private const string Url = "memcached://localhost/get/k";

    private const string Value = "VALUE k 0 1\r\nv\r\nEND\r\n";

    private const string Error = "SERVER_ERROR busy\r\n";

    private const string ErrorMessage = "memcached server answered: SERVER_ERROR busy";

    private static readonly UrlErrorScheme Scheme = new("memcached", "/get/k");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [SpecRequirement("CurlSurface:verbose-memcached-1")]
    public Task Verbose_SuccessfulGet_WritesTheConnectionLineToStandardError() =>
        Known.RunCaseAsync(
            ["CurlSurface:verbose-memcached-1"],
            async () => AssertVerboseRun(
                await RunAsync(Route(Value), "-sS", "-v", Url),
                "CurlSurface:verbose-memcached-1",
                "manual: -v",
                "v",
                "* Established connection to localhost (127.0.0.1 port 11211) from "));

    [TestMethod]
    [SpecRequirement("CurlSurface:output-memcached-1")]
    [SpecRequirement("CurlSurface:remote-name-memcached-1")]
    [DataRow("output", "CurlSurface:output-memcached-1")]
    [DataRow("remote-name", "CurlSurface:remote-name-memcached-1")]
    public Task Output_WritesTheValueToTheFileAndNothingToStandardOutput(string check, string requirement) =>
        Known.RunCaseAsync(
            [requirement],
            async () =>
            {
                string directory = CreateTemporaryDirectory();
                try
                {
                    string file = Path.Combine(directory, "k");
                    string[] options = check == "output" ? ["-o", file] : ["--output-dir", directory, "-O"];

                    CurlRunResult result = await RunAsync(Route(Value), ["-sS", .. options, Url]);

                    AssertRun(result, requirement, "manual: -o, -O", 0, string.Empty, string.Empty);
                    Assert.AreEqual("v", File.ReadAllText(file), $"{requirement}: file");
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:write-out-memcached-1")]
    public Task WriteOut_SuccessfulGet_WritesEveryVariableAfterTheValue() =>
        Known.RunCaseAsync(
            ["CurlSurface:write-out-memcached-1"],
            async () => AssertRun(
                await RunAsync(Route(Value), "-sS", "-w", WriteOutFormat, Url),
                "CurlSurface:write-out-memcached-1",
                "manual: -w",
                0,
                $"v0||{Url}|{Url}|memcached|127.0.0.1|11211|1|0.000001",
                string.Empty));

    [TestMethod]
    [SpecRequirement("CurlSurface:fail-memcached-1")]
    [SpecRequirement("CurlSurface:fail-with-body-memcached-1")]
    [DataRow("--fail", "CurlSurface:fail-memcached-1")]
    [DataRow("--fail-with-body", "CurlSurface:fail-with-body-memcached-1")]
    public Task Fail_ErrorReply_StaysExit8(string option, string requirement) =>
        Known.RunCaseAsync(
            [requirement],
            async () => AssertRun(
                await RunAsync(Route(Error), "-sS", option, Url),
                requirement,
                "manual: --fail is for HTTP; ADR-1999: a server error is exit 8",
                8,
                string.Empty,
                $"curl: (8) {ErrorMessage}\n"));

    [TestMethod]
    [SpecRequirement("CurlSurface:max-time-memcached-1")]
    public Task MaxTime_ServerNeverAnswers_Exits28AtTheDeadline() =>
        Known.RunCaseAsync(
            ["CurlSurface:max-time-memcached-1"],
            async () => AssertRun(
                await RunPastMaxTimeAsync(Route(Value), 5, Url, TestContext.CancellationToken),
                "CurlSurface:max-time-memcached-1",
                "manual: -m, EXIT CODES 28",
                28,
                string.Empty,
                "curl: (28) Operation timed out after 5000 milliseconds with 0 bytes received\n"));

    [TestMethod]
    [SpecRequirement("CurlSurface:url-bad-port-memcached-1")]
    [SpecRequirement("CurlSurface:url-bad-percent-encoding-memcached-1")]
    [SpecRequirement("CurlSurface:url-space-memcached-1")]
    [DataRow(UrlErrorChecks.BadPort)]
    [DataRow(UrlErrorChecks.BadPercentEncoding)]
    [DataRow(UrlErrorChecks.Space)]
    public Task MalformedUrl_EndsWithExit3AndCurlsReason(string check) => UrlErrorChecks.MalformedAsync(Scheme, check);

    [TestMethod]
    [SpecRequirement("CurlSurface:unresolvable-host-memcached-1")]
    public Task UnresolvableHost_EndsWithExit6() => UrlErrorChecks.UnresolvableHostAsync(Scheme);

    [TestMethod]
    [SpecRequirement("CurlSurface:connection-refused-memcached-1")]
    public Task ConnectionRefused_EndsWithExit7() => UrlErrorChecks.ConnectionRefusedAsync(Scheme);

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-memcached-1")]
    public Task Silent_MalformedUrl_WritesNothing() => SilentChecks.SilentMalformedAsync(Scheme);

    [TestMethod]
    [SpecRequirement("CurlSurface:show-error-memcached-1")]
    public Task ShowError_MalformedUrl_WritesOnlyTheErrorMessage() => SilentChecks.ShowErrorMalformedAsync(Scheme);

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-refused-memcached-1")]
    public Task Silent_ConnectionRefused_WritesNothing() => SilentChecks.SilentRefusedAsync(Scheme);

    private static TransferSurfaceRoute Route(string reply) => TransferSurfaceRoute.Tcp(11211, () => new MemcachedReferenceStandIn(reply));
}
