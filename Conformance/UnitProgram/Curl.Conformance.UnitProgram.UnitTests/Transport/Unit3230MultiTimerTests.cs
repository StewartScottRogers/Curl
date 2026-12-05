using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class Unit3230MultiTimerTests
{
    [TestMethod]
    public async Task RunAsync_EngineMultiHandle_EveryTimerCheckPassesAndNothingIsWritten()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await new Unit3230MultiTimer().RunAsync(new UnitProgramContext(3230, []) { StandardError = standardError }, CancellationToken.None);

        Assert.AreEqual(string.Empty, standardError.ToString());
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("unit3230", new Unit3230MultiTimer().ProgramName);
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit3230MultiTimer().RunAsync(null!, CancellationToken.None));
    }
}
