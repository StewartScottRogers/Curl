using System.Text;

namespace Curl.Mcp.Protocol.JsonRpc;

[TestClass]
public sealed class JsonRpcMessageParserLoneSurrogateTests
{
    [TestMethod]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"\ud800"}""")]
    [DataRow("""{"jsonrpc":"2.0","id":"\ud800","method":"ping"}""")]
    [DataRow("""{"jsonrpc":"\ud800","id":1,"method":"ping"}""")]
    public void Parse_StringHoldingALoneSurrogate_IsAnInvalidRequestAndDoesNotThrow(string line)
    {
        JsonRpcIncoming message = new JsonRpcMessageParser().Parse(Encoding.UTF8.GetBytes(line));

        JsonRpcInvalidMessage invalid = Assert.IsInstanceOfType<JsonRpcInvalidMessage>(message);
        Assert.AreEqual(JsonRpcErrorCodes.InvalidRequest, invalid.Error.Code);
        Assert.IsNull(invalid.Id);
    }
}
