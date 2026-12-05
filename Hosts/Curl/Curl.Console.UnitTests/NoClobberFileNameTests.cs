namespace Curl.Console;

/// <summary>Pins <see cref="NoClobberFileName" /> as curl 8.23.0 names a taken <c>--no-clobber</c> file (BL-6192).</summary>
[TestClass]
public sealed class NoClobberFileNameTests
{
    [TestMethod]
    [DataRow("a.txt", 1, "a-1.txt")]
    [DataRow("a.txt", 2, "a-2.txt")]
    [DataRow("x.tar.gz", 1, "x.tar-1.gz")]
    [DataRow("noext", 1, "noext.1")]
    [DataRow(".hidden", 1, ".hidden.1")]
    [DataRow("dir.d/f", 1, "dir.d/f.1")]
    [DataRow("dir.d/f.txt", 3, "dir.d/f-3.txt")]
    [DataRow("dir/.hidden", 1, "dir/.hidden.1")]
    [DataRow("a.txt", 9998, "a-9998.txt")]
    public void Numbered_TakenName_PutsTheNumberWhereCurl8230Does(string path, int number, string expected)
    {
        string actual = NoClobberFileName.Numbered(path, number);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Numbered_DotInBackslashDirectory_IsNotAnExtension()
    {
        Assert.AreEqual("dir.d" + (char)92 + "f.1", NoClobberFileName.Numbered("dir.d" + (char)92 + "f", 1));
    }

    [TestMethod]
    public void LastNumber_Is9998()
    {
        Assert.AreEqual(9998, NoClobberFileName.LastNumber);
    }

    [TestMethod]
    public void Numbered_NullPath_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => NoClobberFileName.Numbered(null!, 1));
    }
}
