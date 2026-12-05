using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins <see cref="CommandLineOptions.TakingOverUrlOf" />: the options curl 8.22.0 gives the URL a group skipped for
/// its <c>--etag-save</c> file, which the next group transfers (BL-6144).
/// </summary>
[TestClass]
public sealed class CommandLineOptionsTakingOverUrlTests
{
    private const string SkippedUrl = "http://127.0.0.1:18644/{a,b}";

    private const string OwnUrl = "http://127.0.0.1:18644/c";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void TakingOverUrlOf_ASkippedGroup_KeepsTheseOptionsOverItsUrlOutputAndUploadFile()
    {
        IReadOnlyList<CommandLineOptions> groups = Parse(
            "-o", "o1", "-T", "up", SkippedUrl, "--next", "-s", "-o", "o2", OwnUrl, OwnUrl);

        CommandLineOptions taken = groups[1].TakingOverUrlOf(groups[0]);

        Diagnostics.Assert("URLs", SkippedUrl, string.Join(",", taken.Urls));
        CollectionAssert.AreEqual(new[] { SkippedUrl }, taken.Urls.ToArray());
        CollectionAssert.AreEqual(new[] { "up" }, taken.UploadFiles.ToArray());
        Assert.AreEqual("o1", taken.UrlOutputs.Single().FileName);
        Assert.IsTrue(taken.UrlOutputs.Single().IsUnglobbed);
        Assert.IsTrue(taken.Silent);
        Assert.IsFalse(groups[0].UrlOutputs[0].IsUnglobbed);
        CollectionAssert.AreEqual(new[] { OwnUrl, OwnUrl }, groups[1].Urls.ToArray());
    }

    [TestMethod]
    public void TakingOverUrlOf_ASkippedGroupUnderGlobOff_LeavesNoUploadFile()
    {
        IReadOnlyList<CommandLineOptions> groups = Parse("-g", "-T", "up", SkippedUrl, "--next", OwnUrl);

        CommandLineOptions taken = groups[1].TakingOverUrlOf(groups[0]);

        Diagnostics.Assert("upload files", 0, taken.UploadFiles.Count);
        Assert.IsEmpty(taken.UploadFiles);
    }

    [TestMethod]
    public void TakingOverUrlOf_Null_Throws()
    {
        IReadOnlyList<CommandLineOptions> groups = Parse(OwnUrl);

        Diagnostics.Act("skipped group", "<null>");

        Assert.ThrowsExactly<ArgumentNullException>(() => groups[0].TakingOverUrlOf(null!));
    }

    private IReadOnlyList<CommandLineOptions> Parse(params string[] arguments)
    {
        Diagnostics.ArrangeArguments(arguments);
        return CommandLineParser.Parse(arguments, _ => true).Groups;
    }
}
