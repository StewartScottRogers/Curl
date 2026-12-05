using Curl.Conformance.UnitProgram.Transport;
using Curl.Networking;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class Unit3271ResolveOverrideTests
{
    [TestMethod]
    public async Task RunAsync_ResolveOverridesParse_EveryCheckPassesAndNothingIsWritten()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await RunAsync(new Unit3271ResolveOverride(), standardError);

        Assert.AreEqual(string.Empty, standardError.ToString());
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("unit3271", new Unit3271ResolveOverride().ProgramName);
    }

    [TestMethod]
    public async Task RunAsync_NothingFound_FailsEveryLookupCheckAndNamesTheMissingAddress()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await RunAsync(new Unit3271ResolveOverride(_ => ResolveOverrides.None), standardError);

        string written = standardError.ToString();
        Assert.AreEqual(5, result.ExitCode);
        StringAssert.Contains(written, "unit3271: identical long hostname must match");
        StringAssert.Contains(written, "unit3271: long hostname lookup must remain case insensitive");
        StringAssert.Contains(written, "unit3271: tests[0] failed. the retrieved addr is NULL but tests[0].address[0] is 127.0.0.1.");
        StringAssert.Contains(written, "unit3271: the later entry for a host and port must replace the earlier one");
    }

    [TestMethod]
    public async Task RunAsync_ExtraAndWrongAddresses_FailsBothRows()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await RunAsync(
            new Unit3271ResolveOverride(_ => ResolveOverrides.Parse(["+test.com:80:127.0.0.1,127.0.0.2"])),
            standardError);

        string written = standardError.ToString();
        StringAssert.Contains(written, "tests[0] failed. the retrieved addr is 127.0.0.2 but tests[0].address[1] is NULL.");
        StringAssert.Contains(written, "tests[1] failed. the retrieved addr 127.0.0.1 is not equal to tests[1].address[0] 127.0.0.2.");
        StringAssert.Contains(written, "an entry set again must stay permanent");
        Assert.IsGreaterThan(0, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit3271ResolveOverride().RunAsync(null!, CancellationToken.None));
    }

    private static Task<UnitProgramResult> RunAsync(Unit3271ResolveOverride program, StringWriter standardError) =>
        program.RunAsync(new UnitProgramContext(3271, []) { StandardError = standardError }, CancellationToken.None);
}
