using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins the <c>--libcurl</c> source of a transfer curl's tool performs without setting any option
/// (<see cref="LibcurlSetupFailure.PerformedWithNoOptionSet" />), as curl 8.22.0 writes it (measured 2026-11-29,
/// BL-6162).
/// </summary>
[TestClass]
public sealed class LibcurlSourceCodeNoOptionSetTests
{
    private const string Url = "http://127.0.0.1:18662/a";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Generate_TransferPerformedWithNoOptionSet_WritesOnlyItsPerformCall()
    {
        CommandLineOptions options = CommandLineParser.Parse([Url], _ => true).Groups[0];
        LibcurlTransfer setUp = new(options, Url);
        LibcurlTransfer noOption = new(options, string.Empty) { SetupFailure = LibcurlSetupFailure.PerformedWithNoOptionSet };

        string alone = LibcurlSourceCode.Generate([setUp], isWindows: true);
        string followed = LibcurlSourceCode.Generate([setUp, noOption], isWindows: true);

        const string Cleanup = "  curl_easy_cleanup(curl);\n";
        string expected = alone.Replace(Cleanup, "\n  result = curl_easy_perform(curl);\n\n" + Cleanup, StringComparison.Ordinal);
        Diagnostics.Assert("source", expected, followed);
        Assert.AreEqual(expected, followed);
    }
}
