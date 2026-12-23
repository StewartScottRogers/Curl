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
}
