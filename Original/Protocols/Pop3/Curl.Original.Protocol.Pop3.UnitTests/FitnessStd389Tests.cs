using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins STD-389 for Pop3: with <c>pop3://u:p@h/1 pop3://v:q@h/3 pop3://u:p@h/4</c> curl 8.23.0 keeps
/// u's connection pooled while it opens a second one for v, reuses the first for <c>/4</c>
/// (<c>%{num_connects}</c> 1 1 0) and sends both connections' <c>QUIT</c> at exit.
/// </summary>
[TestClass]
public sealed class FitnessStd389Tests
{
    private const string Greeting = "+OK mock <1.2@x>\r\n";

    private const string CapaReply = "+OK Capability list follows\r\nUSER\r\nSASL PLAIN LOGIN\r\n.\r\n";

    private const string Login = "+ \r\n+OK Authenticated\r\n";

    private const string Message = "+OK 3 octets\r\nhi\r\n.\r\n";

    [TestMethod]
    public async Task ExecuteAsync_UserThenAnotherUserThenFirstUserAgain_ReusesTheFirstConnectionAndQuitsBothAtExit()
    {
        var forU = new Pop3ProtocolHandlerKeptConnectionTests.PoolingConnection(Read(Greeting), Read(CapaReply), Read(Login), Read(Message), Read(Message), Read("+OK Bye\r\n"));
        var forV = new Pop3ProtocolHandlerKeptConnectionTests.PoolingConnection(Read(Greeting), Read(CapaReply), Read(Login), Read(Message), Read("+OK Bye\r\n"));
        var connector = new QueuedConnector(
            ConnectResult.Connected(forU, null),
            ConnectResult.Connected(forU, null, isReused: true),
            ConnectResult.Connected(forV, null, connectionNumber: 1),
            ConnectResult.Connected(forU, null, isReused: true));
        var handlerForU = new Pop3ProtocolHandler(connector, new QueuedTlsProvider(), new ScriptedSaslAuthenticator(("PLAIN", ["\0u\0p"])));
        var handlerForV = new Pop3ProtocolHandler(connector, new QueuedTlsProvider(), new ScriptedSaslAuthenticator(("PLAIN", ["\0v\0q"])));

        TransferResult first = await handlerForU.ExecuteAsync(Context("1", "u", "p"));
        TransferResult second = await handlerForV.ExecuteAsync(Context("3", "v", "q"));
        TransferResult third = await handlerForU.ExecuteAsync(Context("4", "u", "p"));
        bool uClosedBeforeExit = forU.IsClosed;
        bool vClosedBeforeExit = forV.IsClosed;
        await forU.CloseAsync();
        await forV.CloseAsync();

        Assert.IsTrue(first.IsSuccess && second.IsSuccess && third.IsSuccess);
        Assert.IsFalse(uClosedBeforeExit);
        Assert.IsFalse(vClosedBeforeExit);
        Assert.AreEqual("CAPA\r\nAUTH PLAIN\r\nAHUAcA==\r\nRETR 1\r\nRETR 4\r\nQUIT\r\n", forU.SentText);
        Assert.AreEqual("CAPA\r\nAUTH PLAIN\r\nAHYAcQ==\r\nRETR 3\r\nQUIT\r\n", forV.SentText);
    }

    private static TransferContext Context(string message, string user, string password) => new()
    {
        Url = CurlUrl.Parse("pop3://127.0.0.1:18116/" + message),
        Output = Stream.Null,
        Credentials = new NetworkCredential(user, password),
    };

    private static byte[] Read(string text) => Encoding.Latin1.GetBytes(text);
}
