using Curl.Conformance.UnitProgram.Transport;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class Unit1693MqttPartialSendsTests
{
    [TestMethod]
    public async Task RunAsync_TheCProgramsFourScripts_EveryCheckPassesAndNothingIsWritten()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await RunAsync(new Unit1693MqttPartialSends(), standardError);

        Assert.AreEqual(string.Empty, standardError.ToString());
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("unit1693", new Unit1693MqttPartialSends().ProgramName);
        CollectionAssert.AreEqual(new[] { "full", "partial", "zero", "send_error" }, Unit1693MqttPartialSends.CScripts.Select(script => script.Name).ToArray());
    }

    [TestMethod]
    public async Task RunAsync_ScriptWithTooFewSends_FailsWithASendErrorAndNamesTheScript()
    {
        using StringWriter standardError = new();
        Unit1693MqttPartialSends.SendScript script = new("short", [new(26, Unit1693MqttPartialSends.SendAnswer.Accepts)], CurlExitCode.Ok);

        UnitProgramResult result = await RunAsync(new Unit1693MqttPartialSends("ABCDEFGH", [script]), standardError);

        string written = standardError.ToString();
        StringAssert.Contains(written, "unit1693: unexpected send");
        StringAssert.Contains(written, "unit1693: short: unexpected transfer result");
        StringAssert.Contains(written, "unit1693: short: missing packet bytes");
        Assert.IsGreaterThan(0, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_SendLargerThanThePacket_FailsAndTakesOnlyThePacket()
    {
        using StringWriter standardError = new();
        Unit1693MqttPartialSends.SendScript script = new(
            "oversize",
            [new(30, Unit1693MqttPartialSends.SendAnswer.Accepts), new(15, Unit1693MqttPartialSends.SendAnswer.Accepts), new(2, Unit1693MqttPartialSends.SendAnswer.Accepts)],
            CurlExitCode.Ok);

        UnitProgramResult result = await RunAsync(new Unit1693MqttPartialSends("ABCDEFGH", [script]), standardError);

        StringAssert.Contains(standardError.ToString(), "unit1693: send script exceeds packet size");
        Assert.AreEqual(1, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit1693MqttPartialSends().RunAsync(null!, CancellationToken.None));
    }

    private static Task<UnitProgramResult> RunAsync(Unit1693MqttPartialSends program, StringWriter standardError) =>
        program.RunAsync(new UnitProgramContext(1693, []) { StandardError = standardError }, CancellationToken.None);
}
