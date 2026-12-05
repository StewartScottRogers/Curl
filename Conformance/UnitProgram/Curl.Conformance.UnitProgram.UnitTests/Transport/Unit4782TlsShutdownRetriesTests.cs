using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class Unit4782TlsShutdownRetriesTests
{
    [TestMethod]
    public async Task RunAsync_SixShutdownScenarios_EveryCheckPassesAndNothingIsWritten()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await new Unit4782TlsShutdownRetries().RunAsync(new UnitProgramContext(4782, []) { StandardError = standardError }, CancellationToken.None);

        Assert.AreEqual(string.Empty, standardError.ToString());
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("unit4782", new Unit4782TlsShutdownRetries().ProgramName);
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit4782TlsShutdownRetries().RunAsync(null!, CancellationToken.None));
    }
}
