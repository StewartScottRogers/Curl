namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1451Tests
{
    [TestMethod]
    public async Task RunAsync_OnThisPlatform_Passes()
    {
        var run = new PortRun(null, 1451);

        LibTestResult result = await new Lib1451().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual("lib1451", new Lib1451().ProgramName);
    }

    [TestMethod]
    public void Test_NotOnWindows_ChecksNothing()
    {
        var check = new LibTestAssertions(new StringWriter());

        Lib1451.Test(check, onWindows: false);

        Assert.AreEqual(0, check.Failures);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Test_OnWindows_CountsAndWidthsHold()
    {
        var error = new StringWriter();
        var check = new LibTestAssertions(error);

        Lib1451.Test(check, onWindows: true);

        Assert.AreEqual(string.Empty, error.ToString());
        Assert.AreEqual(0, check.Failures);
    }

    [TestMethod]
    public void Test_NoCheck_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib1451.Test(null!, onWindows: true));
    }

    [TestMethod]
    public async Task RunAsync_NoContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new Lib1451().RunAsync(null!, CancellationToken.None));
    }
}
