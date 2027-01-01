using System.Net;
using System.Text;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp.Client;

/// <summary>Checks the client exchange against STOMP 1.2, "Connecting", "Client Frames" and "Server Frames".</summary>
[TestClass]
public sealed class StompProtocolHandlerTests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    private const string SendReceipt = "RECEIPT\nreceipt-id:send\n\n\0";

    private const string ConnectFrame = "CONNECT\naccept-version:1.2\nhost:/\nheart-beat:0,0\n\n\0";

    [TestMethod]
    public async Task ExecuteAsync_Body_SendsConnectSendAndDisconnectAndWaitsForTheReceipt()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, SendReceipt, "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/queue/a", new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { ConnectFrame, "SEND\ndestination:/queue/a\ncontent-length:2\ncontent-type:application/octet-stream\npersistent:true\nreceipt:send\n\nhi\0", "DISCONNECT\nreceipt:disconnect\n\n\0" },
            connection.WrittenText.ToArray());
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_ContentTypeHeader_ReplacesTheDefaultAndAppearsOnce()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, SendReceipt, "RECEIPT\nreceipt-id:disconnect\n\n\0");
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("stomp://broker/queue/a"),
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("hi"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["Accept: application/json", "Content-Type: text/plain"] },
        };

        TransferResult result = await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        string send = connection.WrittenText.Single(frame => frame.StartsWith("SEND", StringComparison.Ordinal));
        Assert.AreEqual("SEND\ndestination:/queue/a\ncontent-length:2\ncontent-type:text/plain\npersistent:true\nreceipt:send\n\nhi\0", send);
    }

    [TestMethod]
    [DataRow("Accept: x", "application/octet-stream")]
    [DataRow("content-type;", "application/octet-stream")]
    [DataRow("content-type:", "application/octet-stream")]
    [DataRow(":content-type", "application/octet-stream")]
    public void ContentTypeOf_NoUsableContentType_GivesTheDefault(string header, string expected) =>
        Assert.AreEqual(expected, StompProtocolHandler.ContentTypeOf([header]));

    [TestMethod]
    public void ContentTypeOf_NoHeaders_GivesTheDefault() =>
        Assert.AreEqual("application/octet-stream", StompProtocolHandler.ContentTypeOf(null));

    [TestMethod]
    public void ContentTypeOf_SeveralContentTypes_GivesTheLast() =>
        Assert.AreEqual("b/b", StompProtocolHandler.ContentTypeOf(["content-type: a/a", "CONTENT-TYPE:b/b"]));

    [TestMethod]
    public async Task ExecuteAsync_NoBody_SubscribesAndWritesEachMessageBodyUntilTheServerCloses()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(
            Connected,
            "MESSAGE\nsubscription:0\nmessage-id:1\ndestination:/topic/a b\ncontent-length:3\n\none\0\n",
            "MESSAGE\nsubscription:0\nmessage-id:2\ndestination:/topic/a b\n\ntwo\0");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/topic/a%20b", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(6L, result.BytesTransferred);
        Assert.AreEqual("onetwo", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual("SUBSCRIBE\nid:0\ndestination:/topic/a b\nack:client-individual\n\n\0", connection.WrittenText.ElementAt(1));
    }

    [TestMethod]
    public async Task ExecuteAsync_User_SendsLoginAndPasscodeInConnect()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected);
        TransferContext context = new() { Url = CurlUrl.Parse("stomp://broker/q"), Output = new MemoryStream(), Credentials = new NetworkCredential("guest", "secret") };

        await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual("CONNECT\naccept-version:1.2\nhost:/\nheart-beat:0,0\nlogin:guest\npasscode:secret\n\n\0", connection.WrittenText.First());
    }

    [TestMethod]
    [DataRow("stomp://broker/q", 61613, false)]
    [DataRow("stomps://broker/q", 61614, true)]
    [DataRow("STOMPS://broker:7000/q", 7000, true)]
    [DataRow("stomp://broker:0/q", 0, false)]
    [DataRow("stomps://broker:0/q", 0, true)]
    public async Task ExecuteAsync_Url_ConnectsToItsPortWithTlsForStomps(string url, int port, bool useTls)
    {
        ScriptedStompConnector connector = new(ConnectResult.Refused("refused"));

        TransferResult result = await new StompProtocolHandler(connector).ExecuteAsync(Context(url, new MemoryStream()));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsConnectionRefused);
        Assert.AreEqual("broker", connector.Target!.Host);
        Assert.AreEqual(port, connector.Target.Port);
        Assert.AreEqual(useTls, connector.Target.UseTls);
    }

    [TestMethod]
    [DataRow("stomp://broker")]
    [DataRow("stomp://broker/")]
    public async Task ExecuteAsync_NoDestination_EndsWithUrlMalformatBeforeConnecting(string url)
    {
        ScriptedStompConnector connector = new(ConnectResult.Refused("x"));

        TransferResult result = await new StompProtocolHandler(connector).ExecuteAsync(Context(url, new MemoryStream()));

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual("No STOMP destination found in the URL", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_DestinationEscapesThatAreNotUtf8_EndsWithUrlMalformatBeforeConnecting()
    {
        ScriptedStompConnector connector = new(ConnectResult.Refused("x"));

        TransferResult result = await new StompProtocolHandler(connector).ExecuteAsync(Context("stomp://broker/queue/s%E9", new MemoryStream()));

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual("The STOMP destination in the URL is not valid UTF-8", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    [DataRow("a\nb", "p", "X: y", "login")]
    [DataRow("u", "a\rb", "X: y", "passcode")]
    [DataRow("u", "p", "host: /\nlogin:x", "host")]
    public async Task ExecuteAsync_LineBreakInConnectValue_EndsBeforeConnectingNamingTheField(string user, string password, string header, string field)
    {
        ScriptedStompConnector connector = new(ConnectResult.Refused("x"));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("stomp://broker/q"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(user, password),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = [header] },
        };

        TransferResult result = await new StompProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual($"STOMP {field} holds a line break", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_HostHeader_NamesTheVirtualHostAndKeepsTheRestOfConnect()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("stomp://broker/q"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = ["Host: orders"] },
        };

        await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual("CONNECT\naccept-version:1.2\nhost:orders\nheart-beat:0,0\nlogin:u\npasscode:p\n\n\0", connection.WrittenText.First());
    }

    [TestMethod]
    [DataRow("host: a", "a")]
    [DataRow("HOST:b", "b")]
    [DataRow("host:", "/")]
    [DataRow("x-host: c", "/")]
    public void VirtualHostOf_Header_GivesItsValueOrTheDefault(string header, string expected) =>
        Assert.AreEqual(expected, StompProtocolHandler.VirtualHostOf([header]));

    [TestMethod]
    public void VirtualHostOf_NoHeaders_GivesSlash() =>
        Assert.AreEqual("/", StompProtocolHandler.VirtualHostOf(null));

    [TestMethod]
    public async Task ExecuteAsync_ErrorWithControlCharacters_EscapesThem()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying("ERROR\nmessage:Bad\u001b\n\nbo\u001bdy\n\0"), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual("STOMP server sent ERROR: Bad\\x1B: bo\\x1Bdy", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorWithBody_ReportsMessageAndBody()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying("ERROR\nmessage:Bad CONNECT\n\nAccess refused for user u\n\0"), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("STOMP server sent ERROR: Bad CONNECT: Access refused for user u", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorWithoutBody_KeepsTheShortMessage()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying("ERROR\nmessage:Bad CONNECT\n\n\0"), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual("STOMP server sent ERROR: Bad CONNECT", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorAtConnect_EndsWithLoginDenied()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying("ERROR\nmessage:Bad login\n\n\0"), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("STOMP server sent ERROR: Bad login", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("RECEIPT\nreceipt-id:x\n\n\0", "Unexpected STOMP RECEIPT frame")]
    [DataRow("CONNECTED\nversion:1.1\n\n\0", "STOMP server speaks version 1.1, not 1.2")]
    [DataRow("CONNECTED\n\n\0", "STOMP server speaks version 1.0, not 1.2")]
    [DataRow("CONNECTED\nversion\n\n\0", "STOMP header line without a colon: version")]
    public async Task ExecuteAsync_ConnectNotAccepted_EndsWithWeirdServerReply(string reply, string message)
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying(reply), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("RECEIPT\nreceipt-id:other\n\n\0", "Unexpected STOMP RECEIPT frame")]
    [DataRow("ERROR\n\n\0", "STOMP server sent ERROR: ")]
    public async Task ExecuteAsync_DisconnectNotReceipted_EndsWithWeirdServerReply(string reply, string message)
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying(Connected, SendReceipt, reply), "stomp://broker/q", new MemoryStream(), "hi");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorWhileSubscribed_KeepsBytesWrittenAndEndsWithWeirdServerReply()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "MESSAGE\n\nabc\0ERROR\nmessage:gone\n\n\0");

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(3L, result.BytesTransferred);
        Assert.AreEqual("STOMP server sent ERROR: gone", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("CONNECTED\nversion:1.2\n")]
    public async Task ExecuteAsync_ConnectionEndsBeforeConnected_EndsWithRecvError(string reply)
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying(reply), "stomp://broker/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Connection disconnected", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReadFails_EndsWithRecvError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedStompConnection { FailsReads = true }, "stomp://broker/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_WriteFails_EndsWithSendError()
    {
        TransferResult result = await ExecuteAsync(new ScriptedStompConnection { FailsWrites = true }, "stomp://broker/q", new MemoryStream());

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Failed sending STOMP CONNECT frame", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputFails_EndsWithWriteError()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "MESSAGE\n\nabc\0");

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/q", new FailingStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 3 returned 0", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputFails_NeverAcknowledgesTheMessageSoTheBrokerKeepsIt()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "MESSAGE\nsubscription:0\nmessage-id:1\nack:a-1\n\nabc\0");

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/q", new FailingStream());

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.IsFalse(connection.WrittenText.Any(frame => frame.StartsWith("ACK", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_NoBody_AcknowledgesEachMessageAfterWritingItByItsAckHeader()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(
            Connected,
            "MESSAGE\nsubscription:0\nmessage-id:1\nack:a-1\n\none\0",
            "MESSAGE\nsubscription:0\nmessage-id:2\n\ntwo\0",
            "MESSAGE\nsubscription:0\nmessage-id:3\nack:a-3\n\nthree\0");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/q", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("onetwothree", Encoding.UTF8.GetString(output.ToArray()));
        CollectionAssert.AreEqual(new[] { "ACK\nid:a-1\n\n\0", "ACK\nid:a-3\n\n\0" }, connection.WrittenText.Skip(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_AcknowledgementCannotBeSent_StillEndsOkBecauseTheBodyIsWritten()
    {
        ScriptedStompConnection connection = new(Encoding.UTF8.GetBytes(Connected), Encoding.UTF8.GetBytes("MESSAGE\nsubscription:0\nmessage-id:1\nack:a-1\n\nabc\0")) { FailsWritesAfter = 2 };
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, "stomp://broker/q", output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("abc", Encoding.UTF8.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_NullContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Refused("x"))).ExecuteAsync(null!));

    [TestMethod]
    public void SupportedSchemes_AreStompAndStomps() =>
        CollectionAssert.AreEqual(new[] { "stomp", "stomps" }, new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Refused("x"))).SupportedSchemes.ToArray());

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedStompConnection connection, string url, Stream output, string? body = null) =>
        new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(Context(url, output, body));

    private static TransferContext Context(string url, Stream output, string? body = null) =>
        new() { Url = CurlUrl.Parse(url), Output = output, PostData = body is null ? null : (ReadOnlyMemory<byte>?)Encoding.UTF8.GetBytes(body) };

    private sealed class FailingStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("full");
    }

    [TestMethod]
    [DataRow(null, 1L, CurlExitCode.FilesizeExceeded)]
    [DataRow(5L, null, CurlExitCode.NotBuiltIn)]
    public async Task ExecuteAsync_ResumeOrMaxFileSize_IsNotIgnored_Ext246(long? resumeFrom, long? maxFileSize, CurlExitCode expected)
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "MESSAGE\nsubscription:0\nmessage-id:1\ndestination:/topic/a\n\none\0");
        MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse("stomp://broker/topic/a"), Output = output, ResumeFrom = resumeFrom, MaxFileSize = maxFileSize };

        TransferResult result = await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
    }
}
