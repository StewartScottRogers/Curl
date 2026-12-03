namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib2380Tests
{
    [TestMethod]
    public async Task RunAsync_AsTheBuildWithoutSetrlimit_SucceedsAtOnce()
    {
        var run = new PortRun(null, 2380, "ignored-path");

        LibTestResult result = await new Lib2380().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib2380", new Lib2380().ProgramName);
    }
}
