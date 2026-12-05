using Curl.Engine;

namespace Curl.Console;

/// <summary>
/// STD-290 (BL-6388): curl 8.23.0 ("add Unicode and long-filename support to --create-dir") makes the directories of an
/// output path longer than MAX_PATH on Windows, where 8.22.0 failed them. Runs in a fresh temporary directory it removes
/// afterwards.
/// </summary>
[TestClass]
public sealed class CreateDirsLongPathTests
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "curl-longpath-" + Guid.NewGuid().ToString("N"));

    [TestInitialize]
    public void CreateRoot() => Directory.CreateDirectory(root);

    [TestCleanup]
    public void DeleteRoot() => Directory.Delete(root, recursive: true);

    [TestMethod]
    public void TryCreateDirectory_ProductionPathOverTwoHundredSixtyCharacters_IsMade()
    {
        string path = Path.Combine(root, new string('a', 100), new string('b', 107), new string('c', 68));
        Assert.IsTrue(Path.GetFullPath(path).Length > 260);

        bool created = new PhysicalOutputPaths().TryCreateDirectory(path, out int errorNumber);

        Assert.IsTrue(created);
        Assert.AreEqual(0, errorNumber);
        Assert.IsTrue(Directory.Exists(path));
    }
}
