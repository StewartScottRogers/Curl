using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins fitness finding STD-352 (BL-6507): an expanded variable that still holds a NUL byte is refused
/// with <c>curl: variable contains NUL byte</c>, as the System32 curl 8.23.0 words it, then
/// <c>curl: option --expand-header: variable expansion failure</c>, exit 2. Measured with a file
/// <c>nul.bin</c> of the bytes <c>a\0b</c> and <c>--variable "x@nul.bin" --expand-header "X-N: {{x}}"</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd352Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Parse_ExpandHeaderOfAVariableHoldingANulByte_SaysNulByteAndExitsWithFailedInit()
    {
        RecordingDataFileReader reader = new() { Files = { ["nul.bin"] = [0x61, 0x00, 0x62] } };
        string[] arguments = ["-sS", "--variable", "x@nul.bin", "--expand-header", "X-N: {{x}}", "http://127.0.0.1:1/"];
        Diagnostics.ArrangeArguments(arguments);

        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => false, new EmptyPasswordPrompt(), reader);
        Diagnostics.ActParse(result);

        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal!.ExitCode);
        Assert.AreEqual("curl: variable contains NUL byte", result.Refusal.StandardErrorLines[0]);
        Assert.AreEqual("curl: option --expand-header: variable expansion failure", result.Refusal.StandardErrorLines[1]);
    }
}
