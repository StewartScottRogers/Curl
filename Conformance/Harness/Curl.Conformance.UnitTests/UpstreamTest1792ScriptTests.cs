namespace Curl.Conformance;

/// <summary>
/// Pins <see cref="UpstreamTest1792Script"/>: upstream's <c>tests/test1792.pl</c> failing a transfer whose
/// <c>time_total - time_appconnect</c> reached 2.8 seconds, and a file it cannot read or parse.
/// </summary>
[TestClass]
public sealed class UpstreamTest1792ScriptTests
{
    private const string Script = "/srcdir/test1792.pl";

    private string folder = null!;

    [TestInitialize]
    public void CreateFolder() =>
        folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "log", $"test1792-{Guid.NewGuid():N}")).FullName.Replace('\\', '/');

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(folder, recursive: true);

    private int ExitCodeFor(string content)
    {
        string file = $"{folder}/stdout1792";
        File.WriteAllText(file, content);
        return UpstreamTest1792Script.Run($"{Script} {file}")!.ExitCode;
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("/srcdir/test3500.pl a")]
    public void Run_AnotherProgram_ReturnsNull(string arguments)
    {
        Assert.IsNull(UpstreamTest1792Script.Run(arguments));
    }

    [TestMethod]
    [DataRow("2.100000 0.050000", 0)]
    [DataRow("2.799000 0.000000", 0)]
    [DataRow("2.800000 0.000000", 1)]
    [DataRow("5.000000 0.100000", 1)]
    [DataRow("3.000000 0.300000", 0)]
    [DataRow("abc 0", 0)]
    [DataRow("2.9x 0", 1)]
    [DataRow("2.100000 0.050000\nsecond line", 0)]
    public void Run_TotalMinusAppConnect_FailsOnlyAtTheLimit(string content, int expectedExitCode)
    {
        Assert.AreEqual(expectedExitCode, ExitCodeFor(content));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("2.1")]
    [DataRow("   ")]
    public void Run_NoSecondNumber_ExitsOne(string content)
    {
        Assert.AreEqual(1, ExitCodeFor(content));
    }

    [TestMethod]
    public void Run_AtTheLimitOrPastIt_SaysTheMeasuredSeconds()
    {
        string file = $"{folder}/stdout1792";
        File.WriteAllText(file, "3.000000 0.100000");

        Assert.AreEqual(
            new UpstreamPerlOneLinerResult(1, "time_total 3.000 - time_appconnect 0.100 = 2.900 s, limit 2.8 s"),
            UpstreamTest1792Script.Run($"{Script} {file}"));
    }

    [TestMethod]
    public void Run_MissingFile_ExitsOne()
    {
        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, ""), UpstreamTest1792Script.Run($"{Script} {folder}/none"));
    }

    [TestMethod]
    public void Run_NoFileArgument_ExitsOne()
    {
        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, ""), UpstreamTest1792Script.Run(Script));
    }

    [TestMethod]
    public void Run_NullArguments_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => UpstreamTest1792Script.Run(null!));
    }
}
