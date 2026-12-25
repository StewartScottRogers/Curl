using System.Text.RegularExpressions;

namespace Curl.Extension.Abstractions;

[TestClass]
public sealed class ServerTextEscapingTests
{
    [TestMethod]
    [DataRow("a\u001b[31mred", "a\\x1B[31mred", DisplayName = "escape sequence")]
    [DataRow("one\r\ntwo\tx\0", "one\\x0D\\x0Atwo\\x09x\\x00", DisplayName = "line breaks, tab and NUL")]
    [DataRow("\u007f\u009b", "\\x7F\\x9B", DisplayName = "DEL and a C1 control")]
    [DataRow("caf\u00e9 \\x1B", "caf\u00e9 \\x1B", DisplayName = "printable text stays")]
    public void EscapeControlCharacters_Text_HasNoControlCharacterLeft(string text, string expected)
    {
        Assert.AreEqual(expected, ServerTextEscaping.EscapeControlCharacters(text));
    }

    [TestMethod]
    [DataRow("a\r\nb\tc", "a\\x0D\\x0Ab\\x09c", DisplayName = "line breaks and tab")]
    [DataRow("dir\\file \\xyz \\x4", "dir\\file \\xyz \\x4", DisplayName = "backslashes that read as no escape stay")]
    [DataRow("\\x4g \\q41", "\\x4g \\q41", DisplayName = "one hexadecimal digit, or another letter, is no escape")]
    [DataRow("a\\x0Ab", "a\\x5Cx0Ab", DisplayName = "a backslash that reads as an escape")]
    [DataRow("\\\\xfF\n", "\\\\x5CxfF\\x0A", DisplayName = "two backslashes before an escape lookalike")]
    [DataRow("\\\n", "\\\\x0A", DisplayName = "a backslash before a line feed")]
    public void EscapeListedName_Name_ReadsBackFromOneLine(string name, string expected)
    {
        var line = ServerTextEscaping.EscapeListedName(name);

        Assert.AreEqual(expected, line);
        Assert.AreEqual(name, Regex.Replace(line, @"\\x([0-9A-Fa-f]{2})", match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString()));
    }
}
