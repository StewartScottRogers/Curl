using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-415: once the session is open, a response line holding a NUL byte is exit 8 and curl 8.23.0 still sends
/// <c>QUIT</c>; a NUL byte in the greeting sends nothing.
/// </summary>
[TestClass]
public sealed class FitnessStd415Tests
{
    private const string Opening = "+OK POP3 ready <1.2@localhost>\r\n+OK Capability list follows\r\nUSER\r\nSASL PLAIN LOGIN\r\n.\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string replies)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies));
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("pop3://127.0.0.1:18415/1"), Output = Stream.Null });
        return (StampedTimings.Without(result), Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_RetrStatusHoldsANulByte_FailsWithExit8AfterQuit()
    {
        (TransferResult result, string sent) = await RunAsync(Opening + "+OK a\0b\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("NUL byte in server response line", result.ErrorMessage);
        Assert.EndsWith("RETR 1\r\nQUIT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingHoldsANulByte_SendsNoQuit()
    {
        (TransferResult result, string sent) = await RunAsync("+OK hel\0lo\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, sent);
    }
}
