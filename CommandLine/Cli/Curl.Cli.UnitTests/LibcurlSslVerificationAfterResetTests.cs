namespace Curl.Cli;

/// <summary>
/// Pins that <see cref="LibcurlSourceCode" /> writes <c>CURLOPT_SSL_VERIFYPEER</c> and
/// <c>CURLOPT_SSL_VERIFYHOST</c> after every <c>curl_easy_reset</c>, as curl 8.23.0 does (STD-293, BL-6399).
/// Measured with Windows' curl 8.23.0: <c>--libcurl lc.c URL --next URL --next URL</c> writes neither line for
/// the first handle and both with <c>1L</c> after each of the two resets, whatever the later groups hold.
/// </summary>
[TestClass]
public sealed class LibcurlSslVerificationAfterResetTests
{
    private const string VerifyPeerOn = "  curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 1L);\n  curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 1L);\n";

    [TestMethod]
    public void Generate_ThreePlainTransfers_WritesVerificationOnAfterEachResetButNotBeforeTheFirst()
    {
        CommandLineOptions options = Parse("--libcurl", "-", "http://127.0.0.1:1/get");

        string source = GenerateSource([(options, "http://127.0.0.1:1/get"), (options, "http://127.0.0.1:1/get"), (options, "http://127.0.0.1:1/get")]);

        Assert.AreEqual(2, source.Split("curl_easy_reset(curl);\n").Length - 1);
        Assert.AreEqual(2, source.Split(VerifyPeerOn).Length - 1);
        Assert.AreEqual(2, source.Split("CURLOPT_SSL_VERIFYPEER, 1L").Length - 1);
    }

    [TestMethod]
    public void Generate_LaterTransferWithHeaderOnly_StillWritesVerificationOn()
    {
        CommandLineOptions first = Parse("--libcurl", "-", "http://127.0.0.1:1/get");
        CommandLineOptions second = Parse("-H", "X: 1", "http://127.0.0.1:1/get");

        string source = GenerateSource([(first, "http://127.0.0.1:1/get"), (second, "http://127.0.0.1:1/get")]);

        Assert.AreEqual(1, source.Split(VerifyPeerOn).Length - 1);
    }

    [TestMethod]
    public void Generate_SingleTransfer_WritesNoVerificationLines()
    {
        CommandLineOptions options = Parse("--libcurl", "-", "http://127.0.0.1:1/get");

        string source = GenerateSource([(options, "http://127.0.0.1:1/get")]);

        Assert.IsFalse(source.Contains("CURLOPT_SSL_VERIFY", StringComparison.Ordinal));
    }

    private CommandLineOptions Parse(params string[] arguments)
    {
        return CommandLineParser.Parse(arguments).Options!;
    }

    private string GenerateSource(IReadOnlyList<(CommandLineOptions, string)> transfers)
    {
        return LibcurlSourceCode.Generate(transfers);
    }
}
