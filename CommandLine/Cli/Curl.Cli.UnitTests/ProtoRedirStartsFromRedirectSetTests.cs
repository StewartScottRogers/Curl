using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins BL-7530: <c>--proto-redir</c> starts from curl's redirect set (<c>http</c>, <c>https</c>, <c>ftp</c>,
/// <c>ftps</c>), not from every protocol, so <c>-ftp</c> or <c>+scp</c> never lets a redirect reach <c>file</c>. The
/// expected sets are what curl 8.24.0 writes to <c>CURLOPT_REDIR_PROTOCOLS_STR</c> under <c>--libcurl -</c>,
/// measured on 2026-12-28.
/// </summary>
[TestClass]
public sealed class ProtoRedirStartsFromRedirectSetTests
{
    private const string Url = "http://127.0.0.1:1/";

    private const string CurlsSchemes = "dict,file,ftp,ftps,gopher,gophers,http,https,imap,imaps,ldap,ldaps,mqtt,mqtts,pop3,pop3s,rtsp,scp,sftp,smtp,smtps,telnet,tftp,ws,wss";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    // A name without a sign adds, as + does, so it narrows nothing: the form most likely to be written.
    [DataRow("http,https", "ftp,ftps,http,https")]
    [DataRow("https", "ftp,ftps,http,https")]
    [DataRow("scp", "ftp,ftps,http,https,scp")]
    [DataRow("http,file", "file,ftp,ftps,http,https")]
    [DataRow("-ftp", "ftps,http,https")]
    [DataRow("+scp", "ftp,ftps,http,https,scp")]
    [DataRow("-scp", "ftp,ftps,http,https")]
    [DataRow("+file", "file,ftp,ftps,http,https")]
    [DataRow("+http", "ftp,ftps,http,https")]
    [DataRow("-ftp,+ftp", "ftp,ftps,http,https")]
    [DataRow(",", "ftp,ftps,http,https")]
    [DataRow("-all,+http", "http")]
    [DataRow("=https", "https")]
    [DataRow("all", CurlsSchemes)]
    public void Parse_ProtoRedirValue_StartsFromTheRedirectSet(string value, string expected)
    {
        AssertRedirectSchemes(["--proto-redir", value], expected);
    }

    [TestMethod]
    public void Parse_ProtoRedirTwice_StartsFromTheRedirectSetAgain()
    {
        AssertRedirectSchemes(["--proto-redir", "=http", "--proto-redir", "-ftp"], "ftps,http,https");
    }

    [TestMethod]
    [DataRow("-http,-https,-ftp,-ftps")]
    [DataRow("-all")]
    public void Parse_ProtoRedirLeavingNothing_IsBadlyUsed(string value)
    {
        CommandLineParseResult result = Parse(["--proto-redir", value], []);

        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual("curl: option --proto-redir: is badly used here", result.Refusal.StandardErrorLines[0]);
    }

    [TestMethod]
    [DataRow("-ftp", "ftps,http,https")]
    [DataRow("all", CurlsSchemes)]
    [DataRow("+s3", "ftp,ftps,http,https,s3")]
    public void Parse_ProtoRedirWithExtensionSchemes_AllowsOneOnlyWhenNamed(string value, string expected)
    {
        CommandLineParseResult result = Parse(["--proto-redir", value], ["s3", "plugin"]);

        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(expected, Listed(result));
    }

    private void AssertRedirectSchemes(string[] options, string expected)
    {
        CommandLineParseResult result = Parse(options, []);

        Assert.IsTrue(result.IsAccepted);
        Diagnostics.Assert("allowed redirect schemes", expected, Listed(result));
        Assert.AreEqual(expected, Listed(result));
    }

    private static string Listed(CommandLineParseResult result) =>
        string.Join(',', result.Options!.AllowedRedirectProtocols!.Order(StringComparer.Ordinal));

    private CommandLineParseResult Parse(string[] options, string[] extensionSchemes)
    {
        string[] arguments = [.. options, Url];
        Diagnostics.ArrangeArguments(arguments);
        return CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), new RecordingDataFileReader(), new DefaultConfigFileSearch(static _ => null, false, null, null), false, static _ => null, false, false, false, [], true, extensionSchemes);
    }
}
