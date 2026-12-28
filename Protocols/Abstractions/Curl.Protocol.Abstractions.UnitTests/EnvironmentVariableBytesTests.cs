namespace Curl.Protocol.Abstractions.UnitTests;

[TestClass]
public sealed class EnvironmentVariableBytesTests
{
    [TestMethod]
    public void Read_AValueHoldingAReplacedByte_IsDecodedFromItsBytes_Std631() =>
        Assert.AreEqual("a\uDCE9b", EnvironmentVariableBytes.Read("V", _ => "a\uFFFDb", _ => [(byte)'a', 0xE9, (byte)'b']));

    [TestMethod]
    [DataRow("plain")]
    [DataRow(null)]
    public void Read_AValueWithNothingReplaced_IsTheTextItIs(string? value) =>
        Assert.AreEqual(value, EnvironmentVariableBytes.Read("V", _ => value, _ => throw new InvalidOperationException()));

    [TestMethod]
    public void Read_WhereBytesCannotBeRead_KeepsTheText()
    {
        Assert.AreEqual("\uFFFD", EnvironmentVariableBytes.Read("V", _ => "\uFFFD", null));
        Assert.AreEqual("\uFFFD", EnvironmentVariableBytes.Read("V", _ => "\uFFFD", _ => null));
    }

    [TestMethod]
    public void Read_AVariableThatIsNotSet_IsNull() =>
        Assert.IsNull(EnvironmentVariableBytes.Read("CURL_NO_SUCH_VARIABLE_BL7475"));
}
