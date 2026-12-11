using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-439: a server that stops answering the POP3 control connection ends the transfer after the server response
/// timeout with exit 28 and <c>server response timeout</c>, and sends no <c>QUIT</c>, as curl's pingpong timeout does.
/// </summary>
[TestClass]
public sealed class FitnessStd439Tests
{
    [TestMethod]
    public async Task ExecuteAsync_CapaNeverAnswered_ExitsOperationTimedOutWithoutQuit()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK mock\r\n")) { HangsWhenExhausted = true };
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());

        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("pop3://127.0.0.1:18439/1"), Output = Stream.Null, TimeProvider = new ServerResponseExpiredClock() });

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.DoesNotContain("QUIT", Encoding.Latin1.GetString(connection.Sent));
    }
}
