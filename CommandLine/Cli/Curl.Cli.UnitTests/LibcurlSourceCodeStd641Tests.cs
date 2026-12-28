using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// The <c>--libcurl</c> lines STD-641 found missing (BL-7503), measured with curl 8.24.0 on 2026-12-27: its OpenSSL
/// build (Linux) writes the TLS ones, its Windows (Schannel) build does not, and both write the HTTP version of a
/// build that has HTTP/2 and HTTP/3. <c>--mptcp</c>'s line comes before <c>CURLOPT_STDERR</c>, and
/// <c>--proto</c> lists libcurl's schemes only.
/// </summary>
[TestClass]
public sealed class LibcurlSourceCodeStd641Tests
{
    private const string Url = "https://127.0.0.1:1/x";

    private const string AllTlsOptions =
        "--cert-status|--doh-cert-status|--curves|X25519|--sigalgs|ed25519|--tls13-ciphers|t|--proxy-tls13-ciphers|u|--engine|e|--ciphers|c|--ssl|-k|--ssl-allow-beast";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Generate_OpenSslBuild_WritesTheTlsLinesInCurlsOrder()
    {
        string source = Generate(AllTlsOptions, isWindows: false);

        string expected =
            "  curl_easy_setopt(curl, CURLOPT_SSL_EC_CURVES, \"X25519\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_SIGNATURE_ALGORITHMS, \"ed25519\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 0L);\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 0L);\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_VERIFYSTATUS, 1L);\n"
            + "  curl_easy_setopt(curl, CURLOPT_DOH_SSL_VERIFYSTATUS, 1L);\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSLVERSION, (long)CURL_SSLVERSION_TLSv1_2);\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_OPTIONS, (long)CURLSSLOPT_ALLOW_BEAST);\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSL_CIPHER_LIST, \"c\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_TLS13_CIPHERS, \"t\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_PROXY_TLS13_CIPHERS, \"u\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_SSLENGINE, \"e\");\n"
            + "  curl_easy_setopt(curl, CURLOPT_USE_SSL, (long)CURLUSESSL_TRY);\n";
        Assert.Contains(expected, source);
    }

    [TestMethod]
    [DataRow("CURLOPT_SSL_EC_CURVES")]
    [DataRow("CURLOPT_SSL_SIGNATURE_ALGORITHMS")]
    [DataRow("CURLOPT_SSL_VERIFYSTATUS")]
    [DataRow("CURLOPT_DOH_SSL_VERIFYSTATUS")]
    [DataRow("CURLOPT_TLS13_CIPHERS")]
    [DataRow("CURLOPT_PROXY_TLS13_CIPHERS")]
    [DataRow("CURLOPT_SSLENGINE")]
    public void Generate_SchannelBuild_WritesNoOpenSslOnlyLine(string option)
    {
        Assert.DoesNotContain(option, Generate(AllTlsOptions, isWindows: true));
    }

    [TestMethod]
    [DataRow("--http2", "(long)CURL_HTTP_VERSION_2_0", true)]
    [DataRow("--http2", "(long)CURL_HTTP_VERSION_2_0", false)]
    [DataRow("--http2-prior-knowledge", "5L", false)]
    [DataRow("--http3", "(long)CURL_HTTP_VERSION_3", true)]
    [DataRow("--http3-only", "(long)CURL_HTTP_VERSION_3ONLY", true)]
    public void Generate_HttpVersionOption_WritesTheVersion(string option, string value, bool isWindows)
    {
        Assert.Contains($"  curl_easy_setopt(curl, CURLOPT_HTTP_VERSION, {value});\n", Generate(option, isWindows));
    }

    [TestMethod]
    public void Generate_Mptcp_ListsTheOpenSocketFunctionBeforeStderr()
    {
        Assert.Contains(
            "  CURLOPT_ERRORBUFFER was set to an object pointer\n  CURLOPT_OPENSOCKETFUNCTION was set to a function pointer\n  CURLOPT_STDERR was set to an object pointer\n",
            Generate("--mptcp", isWindows: false));
    }

    [TestMethod]
    public void Generate_ProtoWithExtensionSchemesAllowed_ListsLibcurlsSchemesOnly()
    {
        CommandLineOptions options = Parse("--proto|=http|" + Url);
        options.AllowedProtocols = new HashSet<string> { "abfs", "https", "http", "syslog" };
        options.AllowedRedirectProtocols = new HashSet<string> { "xmpp", "ftp" };

        string source = LibcurlSourceCode.Generate([new LibcurlTransfer(options, Url)], isWindows: false);

        Assert.Contains("  curl_easy_setopt(curl, CURLOPT_PROTOCOLS_STR, \"http,https\");\n  curl_easy_setopt(curl, CURLOPT_REDIR_PROTOCOLS_STR, \"ftp\");\n", source);
    }

    private string Generate(string arguments, bool isWindows)
    {
        string source = LibcurlSourceCode.Generate([new LibcurlTransfer(Parse(arguments + "|" + Url), Url)], isWindows);
        Diagnostics.Act("source", source);
        return source;
    }

    private CommandLineOptions Parse(string arguments)
    {
        string[] parsedArguments = ["-s", .. arguments.Split('|')];
        Diagnostics.ArrangeArguments(parsedArguments);
        // As a build with a QUIC library reads it, so --http3 reaches the generator.
        return CommandLineParser.Parse(parsedArguments, _ => true, new EmptyPasswordPrompt(), DiskDataFileReader.ForProcess, new DefaultConfigFileSearch(_ => null, isWindows: false, null, null), isWindows: false, _ => null, actsAsQuicBuild: true).Options!;
    }
}
