using Curl.Testing;

namespace Curl.Conformance;

/// <summary>
/// Pins <see cref="UpstreamCommandLineSplitter"/> against how a POSIX shell splits the command
/// <c>runtests.pl</c> hands it.
/// </summary>
[TestClass]
public sealed class UpstreamCommandLineSplitterTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("a b\tc", new[] { "a", "b", "c" })]
    [DataRow("  a \n b\r\n", new[] { "a", "b" })]
    [DataRow("'a b' \"c d\"", new[] { "a b", "c d" })]
    [DataRow("x'a'\"b\"y", new[] { "xaby" })]
    [DataRow("'' \"\"", new[] { "", "" })]
    [DataRow("'a\\\"b'", new[] { "a\\\"b" })]
    [DataRow("\"a\\\"b\\\\c\\$d\\`e\\nf\"", new[] { "a\"b\\c$d`e\\nf" })]
    [DataRow("a\\ b\\'c", new[] { "a b'c" })]
    [DataRow("a\\", new[] { "a" })]
    [DataRow("\"a\\", new[] { "a\\" })]
    [DataRow("'open", new[] { "open" })]
    [DataRow("'|;&<>$`' \"|;&<>\"", new[] { "|;&<>$`", "|;&<>" })]
    [DataRow("", new string[0])]
    // The bytes EF BC A0 (U+FF20) and C2 85 (U+0085) hold 0xA0 and 0x85, which are not blanks (test2952).
    [DataRow("u http://prefixï¼ suffix/echo -v", new[] { "u", "http://prefix＠suffix/echo", "-v" })]
    [DataRow("aÂ\u0085b c", new[] { "a\u0085b", "c" })]
    public void Split_SplitsAsTheShellDoes(string command, string[] expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("command", command);

        UpstreamCommandLine line = UpstreamCommandLineSplitter.Split(command);

        diagnostics.Act("arguments", string.Join(" | ", line.Arguments.Select(argument => $"[{argument}]")));
        diagnostics.Act("unsupported shell syntax", line.UnsupportedShellSyntax);
        diagnostics.Assert("arguments", string.Join(" | ", expected.Select(argument => $"[{argument}]")), string.Join(" | ", line.Arguments.Select(argument => $"[{argument}]")));
        diagnostics.Assert("unsupported shell syntax", null, line.UnsupportedShellSyntax);
        CollectionAssert.AreEqual(expected, line.Arguments.ToArray());
        Assert.IsNull(line.UnsupportedShellSyntax);
    }

    [TestMethod]
    [DataRow("a | b", '|')]
    [DataRow("a;b", ';')]
    [DataRow("a & b", '&')]
    [DataRow("a < b", '<')]
    [DataRow("a > b > c", '>')]
    [DataRow("$HOME", '$')]
    [DataRow("`id` |", '`')]
    [DataRow("\"a $HOME\"", '$')]
    [DataRow("\"\\$a `id`\"", '`')]
    public void Split_ReportsTheFirstShellSyntaxAShellWouldActOn(string command, char expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("command", command);

        UpstreamCommandLine line = UpstreamCommandLineSplitter.Split(command);

        diagnostics.Act("unsupported shell syntax", line.UnsupportedShellSyntax);
        diagnostics.Assert("unsupported shell syntax", expected, line.UnsupportedShellSyntax);
        Assert.AreEqual(expected, line.UnsupportedShellSyntax);
    }

    [TestMethod]
    [DataRow("u --etag-save - >> log/out321", new[] { "u", "--etag-save", "-" }, "log/out321", true)]
    [DataRow("u > 'log/a b'", new[] { "u" }, "log/a b", false)]
    [DataRow("u >log/a -v", new[] { "u", "-v" }, "log/a", false)]
    [DataRow("u '>' x", new[] { "u", ">", "x" }, null, false)]
    public void Split_ReadsAStandardOutputRedirectAsTheShellDoes(string command, string[] arguments, string? file, bool appends)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("command", command);

        UpstreamCommandLine line = UpstreamCommandLineSplitter.Split(command);

        diagnostics.Act("arguments", string.Join(" | ", line.Arguments));
        diagnostics.Act("file", line.StandardOutputFile);
        diagnostics.Assert("file", file, line.StandardOutputFile);
        CollectionAssert.AreEqual(arguments, line.Arguments.ToArray());
        Assert.AreEqual(file, line.StandardOutputFile);
        Assert.AreEqual(appends, line.AppendsStandardOutput);
        Assert.IsNull(line.UnsupportedShellSyntax);
    }

    [TestMethod]
    [DataRow("u 2>log/a")]
    [DataRow("u >")]
    [DataRow("u >>> log/a")]
    [DataRow("u > > log/a")]
    public void Split_ReportsARedirectItDoesNotCarryOut(string command)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("command", command);

        UpstreamCommandLine line = UpstreamCommandLineSplitter.Split(command);

        diagnostics.Act("unsupported shell syntax", line.UnsupportedShellSyntax);
        diagnostics.Assert("unsupported shell syntax", '>', line.UnsupportedShellSyntax);
        Assert.AreEqual('>', line.UnsupportedShellSyntax);
    }

    [TestMethod]
    public void Split_DecodesEachArgumentAsUtf8()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        const string command = "Ã©";
        diagnostics.Arrange("command", command);

        UpstreamCommandLine line = UpstreamCommandLineSplitter.Split(command);

        diagnostics.Act("first argument", line.Arguments[0]);
        diagnostics.Diff("first argument", "é", line.Arguments[0]);
        Assert.AreEqual("é", line.Arguments[0]);
    }
}
