using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Silent;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.UrlErrors;
using static Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams.TransferSurfaceCaseRun;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Memcached;

/// <summary>
/// curl's generic transfer options and URL errors for <c>memcached://</c> and <c>memcacheds://</c> (run with <c>-k</c>): each transfer check runs <c>get k</c> against a
/// stand-in that answers with the value <c>v</c> or with <c>SERVER_ERROR busy</c>. Expected values come from curl
/// 8.22.0's manual page and, for the exit code of an error reply, ADR-1999.
/// </summary>
[TestClass]
public sealed class MemcachedTransferSurfaceCases
{
    private const string Value = "VALUE k 0 1\r\nv\r\nEND\r\n";

    private const string Error = "SERVER_ERROR busy\r\n";

    private const string ErrorMessage = "memcached server answered: SERVER_ERROR busy";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [SpecRequirement("CurlSurface:verbose-memcached-1")]
    [SpecRequirement("CurlSurface:verbose-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task Verbose_SuccessfulGet_WritesTheConnectionLineToStandardError(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:verbose-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:verbose-{scheme}-1";
                AssertVerboseRun(await RunAsync(Route(scheme, Value), "-sS", "-v", Url(scheme)), requirement, "manual: -v", "v", ConnectionLines(scheme));
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:output-memcached-1")]
    [SpecRequirement("CurlSurface:output-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task Output_File_WritesTheValueToTheFileAndNothingToStandardOutput(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:output-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:output-{scheme}-1";
                string directory = CreateTemporaryDirectory();
                try
                {
                    string file = Path.Combine(directory, "value");
                    AssertRun(await RunAsync(Route(scheme, Value), "-sS", "-o", file, Url(scheme)), requirement, "manual: -o", 0, string.Empty, string.Empty);
                    Assert.AreEqual("v", File.ReadAllText(file), $"{requirement}: file");
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:remote-name-memcached-1")]
    [SpecRequirement("CurlSurface:remote-name-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task RemoteName_WritesTheValueToAFileNamedForTheUrlsLastSegment(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:remote-name-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:remote-name-{scheme}-1";
                string directory = CreateTemporaryDirectory();
                try
                {
                    AssertRun(await RunAsync(Route(scheme, Value), "-sS", "--output-dir", directory, "-O", Url(scheme)), requirement, "manual: -O", 0, string.Empty, string.Empty);
                    Assert.AreEqual("v", File.ReadAllText(Path.Combine(directory, "k")), $"{requirement}: file");
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:write-out-memcached-1")]
    [SpecRequirement("CurlSurface:write-out-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task WriteOut_SuccessfulGet_WritesEveryVariableAfterTheValue(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:write-out-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:write-out-{scheme}-1";
                AssertRun(await RunAsync(Route(scheme, Value), "-sS", "-w", WriteOutFormat, Url(scheme)), requirement, "manual: -w", 0, $"v0||{Url(scheme)}|{Url(scheme)}|{scheme}|127.0.0.1|11211|1|0.000001", string.Empty);
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:fail-memcached-1")]
    [SpecRequirement("CurlSurface:fail-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task Fail_ErrorReply_StaysExit8(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:fail-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:fail-{scheme}-1";
                AssertRun(await RunAsync(Route(scheme, Error), "-sS", "--fail", Url(scheme)), requirement, "manual: --fail is for HTTP; ADR-1999: a server error is exit 8", 8, string.Empty, $"curl: (8) {ErrorMessage}\n");
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:fail-with-body-memcached-1")]
    [SpecRequirement("CurlSurface:fail-with-body-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task FailWithBody_ErrorReply_StaysExit8(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:fail-with-body-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:fail-with-body-{scheme}-1";
                AssertRun(await RunAsync(Route(scheme, Error), "-sS", "--fail-with-body", Url(scheme)), requirement, "manual: --fail is for HTTP; ADR-1999: a server error is exit 8", 8, string.Empty, $"curl: (8) {ErrorMessage}\n");
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:max-time-memcached-1")]
    [SpecRequirement("CurlSurface:max-time-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task MaxTime_ServerNeverAnswers_Exits28AtTheDeadline(string scheme) =>
        Known.RunCaseAsync(
            [$"CurlSurface:max-time-{scheme}-1"],
            async () =>
            {
                string requirement = $"CurlSurface:max-time-{scheme}-1";
                AssertRun(await RunPastMaxTimeAsync(Route(scheme, Value), 5, Url(scheme), TestContext.CancellationToken), requirement, "manual: -m, EXIT CODES 28", 28, string.Empty, "curl: (28) Operation timed out after 5000 milliseconds with 0 bytes received\n");
            });

    [TestMethod]
    [SpecRequirement("CurlSurface:url-bad-port-memcached-1")]
    [SpecRequirement("CurlSurface:url-bad-port-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task BadPort_EndsWithExit3(string scheme) =>
        UrlErrorChecks.MalformedAsync(Errors(scheme), UrlErrorChecks.BadPort);

    [TestMethod]
    [SpecRequirement("CurlSurface:url-bad-percent-encoding-memcached-1")]
    [SpecRequirement("CurlSurface:url-bad-percent-encoding-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task BadPercentEncoding_EndsWithExit3(string scheme) =>
        UrlErrorChecks.MalformedAsync(Errors(scheme), UrlErrorChecks.BadPercentEncoding);

    [TestMethod]
    [SpecRequirement("CurlSurface:url-space-memcached-1")]
    [SpecRequirement("CurlSurface:url-space-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task SpaceInTheHost_EndsWithExit3(string scheme) =>
        UrlErrorChecks.MalformedAsync(Errors(scheme), UrlErrorChecks.Space);

    [TestMethod]
    [SpecRequirement("CurlSurface:unresolvable-host-memcached-1")]
    [SpecRequirement("CurlSurface:unresolvable-host-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task UnresolvableHost_EndsWithExit6(string scheme) =>
        UrlErrorChecks.UnresolvableHostAsync(Errors(scheme));

    [TestMethod]
    [SpecRequirement("CurlSurface:connection-refused-memcached-1")]
    [SpecRequirement("CurlSurface:connection-refused-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task ConnectionRefused_EndsWithExit7(string scheme) =>
        UrlErrorChecks.ConnectionRefusedAsync(Errors(scheme));

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-memcached-1")]
    [SpecRequirement("CurlSurface:silent-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task Silent_MalformedUrl_WritesNothing(string scheme) =>
        SilentChecks.SilentMalformedAsync(Errors(scheme));

    [TestMethod]
    [SpecRequirement("CurlSurface:show-error-memcached-1")]
    [SpecRequirement("CurlSurface:show-error-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task ShowError_MalformedUrl_WritesOnlyTheErrorMessage(string scheme) =>
        SilentChecks.ShowErrorMalformedAsync(Errors(scheme));

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-refused-memcached-1")]
    [SpecRequirement("CurlSurface:silent-refused-memcacheds-1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public Task Silent_ConnectionRefused_WritesNothing(string scheme) =>
        SilentChecks.SilentRefusedAsync(Errors(scheme));

    private static string[] ConnectionLines(string scheme)
    {
        const string connection = "* Established connection to localhost (127.0.0.1 port 11211) from ";
        if (scheme == "memcached")
        {
            return [connection];
        }

        return OperatingSystem.IsWindows() ? [connection, "* schannel: "] : ["* SSL connection using TLSv1.", connection];
    }

    private static string Url(string scheme) => $"{scheme}://localhost/get/k";

    private static UrlErrorScheme Errors(string scheme) => new(scheme, "/get/k");

    private static TransferSurfaceRoute Route(string scheme, string reply)
    {
        Func<IReferenceServer> server = () => new MemcachedReferenceStandIn(reply);
        return scheme == "memcacheds" ? TransferSurfaceRoute.Tls(11211, server) : TransferSurfaceRoute.Tcp(11211, server);
    }
}
