using System.Security.Cryptography;
using System.Text;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins <see cref="CurlManual"/> to curl 8.24.0's <c>-M</c>: <c>/ucrt64/bin/curl -M &gt; m.out</c> (Git for Windows 2.98.0-rc2) on
/// Windows on 2026-12-16 wrote 309144 bytes, 8050 lines each ended with CR LF, whose SHA-256 is below.
/// <c>--manual</c> wrote the same bytes, and <c>COLUMNS=40</c> did not change them.
/// </summary>
[TestClass]
public sealed class CurlManualTests
{
    private const string MeasuredSha256 = "393b6aaa065d698b37efa7fd103ea108aae3783c90717df771bb1a5f2df1e7bb";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Lines_JoinedWithCrLf_AreTheMeasuredBytes()
    {
        Diagnostics.Arrange("line terminator", "CR LF");
        IReadOnlyList<string> lines = Lines();
        byte[] bytes = Encoding.ASCII.GetBytes(string.Concat(lines.Select(line => line + "\r\n")));
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Diagnostics.Bytes("manual", bytes);
        Diagnostics.Act("sha-256", sha256);

        Diagnostics.Assert("line count", 8050, lines.Count);
        Diagnostics.Assert("byte count", 309144, bytes.Length);
        Diagnostics.Assert("sha-256", MeasuredSha256, sha256);
        Assert.HasCount(8050, lines);
        Assert.AreEqual(309144, bytes.Length);
        Assert.AreEqual(MeasuredSha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [TestMethod]
    public void Lines_StartWithTheBannerAndEndWithABlankLine()
    {
        Diagnostics.Arrange("lines checked", "first, sixth and last");
        IReadOnlyList<string> lines = Lines();

        Diagnostics.Assert("first line", "\"          _   _ ____  _\"", "\"" + lines[0] + "\"");
        Diagnostics.Assert("sixth line", "NAME", lines[5]);
        Diagnostics.Assert("last line", "\"\"", "\"" + lines[^1] + "\"");
        Assert.AreEqual("          _   _ ____  _", lines[0]);
        Assert.AreEqual("NAME", lines[5]);
        Assert.AreEqual(string.Empty, lines[^1]);
    }

    /// <summary>Returns <see cref="CurlManual.Lines"/>, writing how many there are as a diagnostic.</summary>
    private IReadOnlyList<string> Lines()
    {
        IReadOnlyList<string> lines = CurlManual.Lines();
        Diagnostics.Act("line count", lines.Count);
        return lines;
    }
}
