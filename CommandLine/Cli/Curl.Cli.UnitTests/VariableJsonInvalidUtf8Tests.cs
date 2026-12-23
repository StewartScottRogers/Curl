using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins STD-557 (BL-7045): <c>{{x:json}}</c> writes each byte that is not part of valid UTF-8 as
/// <c>\u00xx</c>, as curl 8.24.0 does (measured 2026-12-23).
/// </summary>
[TestClass]
public sealed class VariableJsonInvalidUtf8Tests
{
    [TestMethod]
    [DataRow("FFFE", @"\u00ff\u00fe")]
    [DataRow("C328", @"\u00c3(")]
    [DataRow("E282", @"\u00e2\u0082")]
    [DataRow("EDA080", @"\u00ed\u00a0\u0080")]
    [DataRow("C0AF", @"\u00c0\u00af")]
    [DataRow("F4908080", @"\u00f4\u0090\u0080\u0080")]
    [DataRow("00FF41", @"\u0000\u00ffA")]
    public void Apply_JsonOfInvalidUtf8_EscapesEachByte(string hex, string expected) =>
        Assert.AreEqual(expected, Encoding.ASCII.GetString(Json(hex)));

    [TestMethod]
    [DataRow("C3A9")]
    [DataRow("E282AC")]
    [DataRow("F09F9880")]
    [DataRow("EFBFBF")]
    [DataRow("7F")]
    public void Apply_JsonOfValidUtf8_KeepsTheBytes(string hex) =>
        CollectionAssert.AreEqual(Convert.FromHexString(hex), Json(hex));

    private static byte[] Json(string hex)
    {
        CommandLineParseResult result = CommandLineParser.Parse(
            ["--variable", "x@-", "--expand-data", "{{x:json}}", "http://127.0.0.1/"],
            _ => true,
            new EmptyPasswordPrompt(),
            new WholeStandardInputDataFileReader(Convert.FromHexString(hex)));
        return result.Options!.PostData!.Value.ToArray();
    }
}
