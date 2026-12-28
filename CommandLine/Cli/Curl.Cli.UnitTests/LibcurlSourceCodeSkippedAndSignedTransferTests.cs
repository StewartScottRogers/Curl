using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins the <c>--libcurl</c> source of transfers <c>--skip-existing</c> skipped and of the <c>--httpsig-*</c>
/// options, as curl 8.24.0 writes it (measured 2026-12-28, BL-7519).
/// </summary>
[TestClass]
public sealed class LibcurlSourceCodeSkippedAndSignedTransferTests
{
    private const string Url = "http://127.0.0.1:1/x";

    private const string Perform = "  result = curl_easy_perform(curl);";

    private const string Reset = "  curl_easy_reset(curl);";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Generate_OnlyTransferSkipped_WritesItsOptionsWithoutTheListOrThePerformCall()
    {
        string source = Source(Skipped());

        Diagnostics.Act("source", source);
        Assert.Contains("CURLOPT_URL", source);
        Assert.DoesNotContain("cannot get generated", source);
        Assert.DoesNotContain(Perform, source);
    }

    [TestMethod]
    public void Generate_PerformedAfterASkippedTransfer_ListsBothTransfersOptionsAndNoReset()
    {
        string source = Source(Skipped(), Performed());

        Diagnostics.Act("source", source);
        Assert.AreEqual(2, Count(source, "CURLOPT_WRITEDATA was set"));
        Assert.AreEqual(1, Count(source, "cannot get generated"));
        Assert.AreEqual(1, Count(source, Perform));
        Assert.DoesNotContain(Reset, source);
        Assert.DoesNotContain("CURLOPT_SSL_VERIFYPEER", source);
    }

    [TestMethod]
    public void Generate_SkippedBetweenPerformedTransfers_ResetsOnlyAfterThePerformedOne()
    {
        string source = Source(Performed(), Skipped(), Performed());

        Diagnostics.Act("source", source);
        Assert.AreEqual(1, Count(source, Reset));
        Assert.AreEqual(2, Count(source, Perform));
        Assert.AreEqual(2, Count(source, "CURLOPT_SSL_VERIFYPEER"));
    }

    [TestMethod]
    public void Generate_Ed25519Signature_WritesTheAlgorithmTheKeyIdAndTheKey()
    {
        string source = Source(Transfer("--httpsig-key", "aabb", "--httpsig-keyid", "k"));

        Diagnostics.Act("source", source);
        Assert.Contains(
            "  curl_easy_setopt(curl, CURLOPT_HTTPSIG_ALGORITHM, 1L);\n"
            + "  curl_easy_setopt(curl, CURLOPT_HTTPSIG_KEYID, \"k\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_HTTPSIG_KEY, \"aabb\");\n",
            source);
        Assert.DoesNotContain("CURLOPT_HTTPAUTH", source);
    }

    [TestMethod]
    public void Generate_NamedAlgorithmAndHeaders_WritesTheAuthBitAndBothLines()
    {
        string source = Source(Transfer("--httpsig-key", "aabb", "--httpsig-keyid", "k", "--httpsig-algo", "HMAC-SHA256", "--httpsig-headers", "@method"));

        Diagnostics.Act("source", source);
        Assert.Contains("CURLOPT_HTTPAUTH, (long)CURLAUTH_NONE |\n                                           256UL);", source);
        Assert.Contains("CURLOPT_HTTPSIG_ALGORITHM, 2L);\n  curl_easy_setopt(curl, CURLOPT_HTTPSIG_HEADERS, \"@method\");", source);
    }

    [TestMethod]
    [DataRow("--httpsig-key", "aabb")]
    [DataRow("--httpsig-keyid", "k")]
    [DataRow("--httpsig-headers", "a")]
    [DataRow("--httpsig-algo", "ed25519")]
    public void Generate_SignatureWithoutKeyAndKeyId_StopsBeforeItsLines(string option, string value)
    {
        string source = Source(Transfer(option, value));

        Diagnostics.Act("source", source);
        Assert.Contains("CURLOPT_USERAGENT", source);
        Assert.DoesNotContain("CURLOPT_HTTPSIG", source);
        Assert.DoesNotContain("CURLOPT_MAXREDIRS", source);
        Assert.DoesNotContain(Perform, source);
    }

    [TestMethod]
    public void Generate_UnsupportedAlgorithm_StopsBeforeItsLines()
    {
        string source = Source(Transfer("--httpsig-key", "aabb", "--httpsig-keyid", "k", "--httpsig-algo", "bogus"));

        Diagnostics.Act("source", source);
        Assert.DoesNotContain("CURLOPT_HTTPSIG", source);
        Assert.DoesNotContain(Perform, source);
    }

    [TestMethod]
    public void Generate_KeyFileText_IsWrittenWithoutItsLineEndings()
    {
        LibcurlTransfer transfer = Transfer("--httpsig-key", "@key", "--httpsig-keyid", "k") with { HttpSignatureKeyFileText = "aa\r\nbb\n" };

        string source = Source(transfer);

        Diagnostics.Act("source", source);
        Assert.Contains("CURLOPT_HTTPSIG_KEY, \"aabb\");", source);
    }

    [TestMethod]
    public void Generate_KeyFileThatGaveNoKey_StopsBeforeTheKey()
    {
        string source = Source(Transfer("--httpsig-key", "@missing", "--httpsig-keyid", "k"));

        Diagnostics.Act("source", source);
        Assert.Contains("CURLOPT_HTTPSIG_KEYID, \"k\");", source);
        Assert.DoesNotContain("CURLOPT_HTTPSIG_KEY,", source);
        Assert.DoesNotContain(Perform, source);
    }

    private static LibcurlTransfer Transfer(params string[] arguments) =>
        new(CommandLineParser.Parse([.. arguments, Url], _ => true).Groups[0], Url);

    private static LibcurlTransfer Performed() => Transfer();

    private static LibcurlTransfer Skipped() => Transfer() with { SkipsExistingOutputFile = true };

    private static string Source(params LibcurlTransfer[] transfers) => LibcurlSourceCode.Generate(transfers, isWindows: true);

    private static int Count(string source, string text) => source.Split(text).Length - 1;
}
