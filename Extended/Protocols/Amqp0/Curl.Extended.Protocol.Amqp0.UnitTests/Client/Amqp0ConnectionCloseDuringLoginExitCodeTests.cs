using Curl.Core;
using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>
/// A connection.close that answers connection.start-ok is a refused login whatever its reply code (RabbitMQ sends 403, Qpid 530);
/// one that answers connection.open, a missing virtual host, is not.
/// </summary>
[TestClass]
public sealed class Amqp0ConnectionCloseDuringLoginExitCodeTests
{
    [TestMethod]
    [DataRow((ushort)530, "NOT_ALLOWED - Authentication failed")]
    [DataRow((ushort)403, "ACCESS_REFUSED - Login was refused")]
    public async Task ExecuteAsync_ConnectionCloseAfterStartOk_EndsWithLoginDenied(ushort replyCode, string replyText)
    {
        ScriptedAmqp0Connection connection = new([.. Frame(Start()), .. Frame(new Amqp0ConnectionClose(replyCode, replyText, 10, 11))]);

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual($"AMQP server sent connection.close: reply code {replyCode}, {replyText}", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow((ushort)404)]
    [DataRow((ushort)530)]
    public async Task ExecuteAsync_ConnectionCloseAfterLoginAnsweringOpen_EndsWithWeirdServerReply(ushort replyCode)
    {
        ScriptedAmqp0Connection connection = new(
            [.. Frame(Start()), .. Frame(new Amqp0ConnectionTune(0, 0, 60)), .. Frame(new Amqp0ConnectionClose(replyCode, "NOT_ALLOWED - vhost not found", 10, 40))]);

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
    }

    private static Amqp0ConnectionStart Start() => new(0, 9, Amqp0FieldTable.Empty, "PLAIN", "en_US");

    private static byte[] Frame(Amqp0Method method) => method.ToFrame(0).ToBytes();

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedAmqp0Connection connection) =>
        new Amqp0ProtocolHandler(new ScriptedAmqp0Connector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("amqp://broker/v/q"), Output = new MemoryStream() });
}
