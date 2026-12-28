namespace Curl.Cli;

/// <summary>
/// Pins STD-616 (BL-7194), small command line differences, as measured with curl 8.24.0 on 2026-12-27.
/// </summary>
[TestClass]
public sealed class FitnessStd616Tests
{
    private const string Url = "http://127.0.0.1:18616/";

    [TestMethod]
    [DataRow(true, "--trace-config -ids --trace-ids -v")]
    [DataRow(true, "--trace-config x --trace-ids -v")]
    [DataRow(false, "--trace-ids -v")]
    [DataRow(false, "--trace-ids --trace-config -ids -v")]
    [DataRow(false, "--trace-config ids -v --no-verbose -v")]
    [DataRow(false, "--trace-config x --trace-ids -v --no-verbose -v")]
    public void Parse_TraceIdsBeforeVerbose_AreKeptOnlyAfterATraceConfig(bool expected, string arguments)
    {
        CommandLineParseResult result = CommandLineParser.Parse([.. arguments.Split(' '), Url]);

        Assert.AreEqual(expected, result.Options!.TraceIds);
    }

    [TestMethod]
    [DataRow(true, "--trace-config -time --trace-time -v")]
    [DataRow(false, "--trace-time -v")]
    public void Parse_TraceTimeBeforeVerbose_IsKeptOnlyAfterATraceConfig(bool expected, string arguments)
    {
        CommandLineParseResult result = CommandLineParser.Parse([.. arguments.Split(' '), Url]);

        Assert.AreEqual(expected, result.Options!.TraceTime);
    }

    [TestMethod]
    public void Parse_EmptySocks5GssapiService_IsRefusedAsABlankArgument()
    {
        CommandLineParseResult result = CommandLineParser.Parse(["--socks5-gssapi-service", "", Url]);

        Assert.AreEqual(2, (int)result.Refusal!.ExitCode);
        Assert.AreEqual("curl: option --socks5-gssapi-service: blank argument where content is expected", result.Refusal.StandardErrorLines[0]);
    }

    [TestMethod]
    [DataRow(true, "-T f -T f http://h/a")]
    [DataRow(false, "-T f -T f http://h/a http://h/b")]
    [DataRow(false, "-T f http://h/a")]
    public void Parse_MoreUploadsThanUrls_WarnsOfMoreOutputOptionsThanUrls(bool warns, string arguments)
    {
        CommandLineParseResult result = CommandLineParser.Parse(arguments.Split(' '));

        Assert.AreEqual(
            warns,
            result.WarningLinesAfterTransfers.Contains("Warning: Got more output options than URLs"));
    }

    [TestMethod]
    [DataRow("http://")]
    [DataRow("ftp://")]
    [DataRow("http:///")]
    [DataRow("http://?x")]
    public void TryResolve_UploadUrlWithNoHost_IsMalformed(string url)
    {
        bool resolved = UploadTransferUrl.TryResolve(url, "f", out string transferUrl);

        Assert.IsFalse(resolved);
        Assert.AreEqual(string.Empty, transferUrl);
    }
}
