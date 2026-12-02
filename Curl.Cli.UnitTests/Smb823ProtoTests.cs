using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins BL-6189 (ADR-1528, decision 2): curl 8.23.0 dropped SMB, so <c>--proto =smb</c> is refused as an unknown
/// name. Measured on the 8.23.0 Schannel reference on 2026-12-02: <c>curl -sS --proto =smb http://127.0.0.1:1/</c>
/// prints <c>curl: unrecognized protocol 'smb'</c>, <c>curl: option --proto: is badly used here</c> and the
/// try-help line, and exits 2.
/// </summary>
[TestClass]
public sealed class Smb823ProtoTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("smb")]
    [DataRow("smbs")]
    public void Parse_ProtoNamingSmb_RefusesItAsUnrecognized(string name)
    {
        CommandLineParseResult result = CommandLineParser.Parse(["-sS", "--proto", "=" + name, "http://127.0.0.1:1/"]);

        CommandLineRefusal? refusal = CommandLineParseDiagnostics.Peek(result.Refusal);
        string[] expected = [$"curl: unrecognized protocol '{name}'", "curl: option --proto: is badly used here", CommandLineRefusal.TryHelpLine];
        Diagnostics.Assert("exit code", CurlExitCode.FailedInit, refusal?.ExitCode);
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(CurlExitCode.FailedInit, refusal?.ExitCode);
        CollectionAssert.AreEqual(expected, refusal?.StandardErrorLines.ToArray());
    }
}
