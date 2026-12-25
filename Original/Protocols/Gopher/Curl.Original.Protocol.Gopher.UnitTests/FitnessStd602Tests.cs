using System.Text;
using Curl.Original.Protocol.Gopher.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher;

/// <summary>
/// Pins STD-602 (BL-7191): the selector and its CRLF are sent in one write, so a server that
/// reads once gets the whole request and does not reset the connection with part of it unread.
/// </summary>
[TestClass]
public sealed class FitnessStd602Tests
{
    [TestMethod]
    [DataRow("gopher://h/1x", "x\r\n")]
    [DataRow("gopher://h/", "\r\n")]
    public async Task ExecuteAsync_Selector_IsSentWithItsCrlfInOneWrite(string url, string request)
    {
        ScriptedConnection connection = new("i\r\n"u8.ToArray());
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
        };

        await new GopherProtocolHandler(FakeConnector.For(connection)).ExecuteAsync(context);

        Assert.AreEqual(1, connection.WriteCount);
        Assert.AreEqual(request, Encoding.ASCII.GetString(connection.Written));
    }
}
