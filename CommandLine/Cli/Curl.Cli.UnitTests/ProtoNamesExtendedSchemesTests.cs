using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Pins EXT-145 (BL-6411): with extensions on, the host hands the parser the schemes they serve and <c>--proto</c> and
/// <c>--proto-redir</c> may name them, allow only one or deny one; with none handed over (<c>CURL_EXTENSIONS=0</c>) the
/// name is unrecognized as in curl (exit 2).
/// </summary>
[TestClass]
public sealed class ProtoNamesExtendedSchemesTests
{
    private static readonly string[] ExtensionSchemes = ["smb", "s3", "redis"];

    [TestMethod]
    public void Parse_ProtoAllowingOnlyAnExtendedScheme_AllowsJustThatScheme()
    {
        CommandLineParseResult result = ParseWith("--proto", "=smb");

        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEquivalent(new[] { "smb" }, result.Options!.AllowedProtocols!.ToArray());
    }

    [TestMethod]
    public void Parse_ProtoDenyingAnExtendedScheme_KeepsEveryOtherScheme()
    {
        CommandLineParseResult result = ParseWith("--proto", "-smb");

        IReadOnlySet<string> allowed = result.Options!.AllowedProtocols!;
        Assert.IsFalse(allowed.Contains("smb"));
        Assert.IsTrue(allowed.Contains("s3"));
        Assert.IsTrue(allowed.Contains("http"));
    }

    [TestMethod]
    public void Parse_ProtoDenyingACurlSchemeAlone_KeepsTheExtendedSchemes()
    {
        CommandLineParseResult result = ParseWith("--proto", "-ftp");

        Assert.IsTrue(result.Options!.AllowedProtocols!.Contains("smb"));
        Assert.IsFalse(result.Options!.AllowedProtocols!.Contains("ftp"));
    }

    [TestMethod]
    public void Parse_ProtoNamesAnExtendedSchemeInAnyCase_ReadsItLowercase()
    {
        CommandLineParseResult result = ParseWith("--proto", "=SMB,+Redis");

        CollectionAssert.AreEquivalent(new[] { "smb", "redis" }, result.Options!.AllowedProtocols!.ToArray());
    }

    [TestMethod]
    public void Parse_ProtoAll_IncludesTheExtendedSchemes()
    {
        CommandLineParseResult result = ParseWith("--proto", "-all,+all");

        Assert.IsTrue(result.Options!.AllowedProtocols!.Contains("s3"));
    }

    [TestMethod]
    public void Parse_ProtoRedirAllowingAnExtendedScheme_AllowsIt()
    {
        CommandLineParseResult result = ParseWith("--proto-redir", "=s3,+http");

        CollectionAssert.AreEquivalent(new[] { "s3", "http" }, result.Options!.AllowedRedirectProtocols!.ToArray());
    }

    [TestMethod]
    [DataRow("--proto")]
    [DataRow("--proto-redir")]
    public void Parse_ExtendedSchemeWithNoneHandedOver_IsUnrecognizedAsInCurl(string option)
    {
        CommandLineParseResult result = CommandLineParser.Parse(["-sS", option, "=smb", "http://127.0.0.1:1/"]);

        CommandLineRefusal? refusal = CommandLineParseDiagnostics.Peek(result.Refusal);
        Assert.AreEqual(CurlExitCode.FailedInit, refusal?.ExitCode);
        Assert.AreEqual("curl: unrecognized protocol 'smb'", refusal?.StandardErrorLines[0]);
    }

    [TestMethod]
    public void Parse_UnknownNameWithExtendedSchemesHandedOver_IsStillUnrecognized()
    {
        CommandLineParseResult result = ParseWith("--proto", "=bogus");

        Assert.AreEqual(CurlExitCode.FailedInit, CommandLineParseDiagnostics.Peek(result.Refusal)?.ExitCode);
    }

    private static CommandLineParseResult ParseWith(string option, string value) =>
        CommandLineParser.Parse(
            ["-sS", option, value, "http://127.0.0.1:1/"],
            static _ => true,
            new EmptyPasswordPrompt(),
            new RecordingDataFileReader(),
            new DefaultConfigFileSearch(static _ => null, false, null, null),
            false,
            static _ => null,
            false,
            false,
            false,
            [],
            true,
            ExtensionSchemes);
}
