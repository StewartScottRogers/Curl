namespace Curl.Console;

/// <summary>Pins <see cref="NoClobberFileName" /> for a name ending in a dot: curl 8.23.0's <c>clobber_name</c> reads a dot with nothing after it as "no extension" and appends <c>.N</c> (STD-291, BL-6397).</summary>
[TestClass]
public sealed class NoClobberTrailingDotTests
{
    [TestMethod]
    [DataRow("a.", 1, "a..1")]
    [DataRow("x.", 2, "x..2")]
    [DataRow("dir/a.", 1, "dir/a..1")]
    [DataRow("a..", 1, "a...1")]
    [DataRow(".", 1, "..1")]
    [DataRow("a.b.", 1, "a.b..1")]
    [DataRow("a.b", 1, "a-1.b")]
    public void Numbered_NameEndingInDot_AppendsDotNumber(string path, int number, string expected)
    {
        Assert.AreEqual(expected, NoClobberFileName.Numbered(path, number));
    }
}
