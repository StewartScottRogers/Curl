using System.Net;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

[TestClass]
public sealed class MemcachedProtocolHandlerTests
{
    private const string Value = "VALUE k 0 2\r\nhi\r\nEND\r\n";

    [TestMethod]
    public async Task A_get_writes_the_value_and_keeps_the_connection()
    {
        var connection = new ScriptedMemcachedConnection(Value);
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(connection));
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = output });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("hi", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(2, result.BytesTransferred);
        Assert.AreEqual(2, result.Report!.DownloadSize);
        Assert.AreEqual("get k\r\n", connection.WrittenText);
        Assert.IsTrue(connection.IsMarkedReusable);
        Assert.IsTrue(connection.IsDisposed);
        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual(("cache", 11211, false, "memcached"), (target.Host, target.Port, target.UseTls, target.PoolScheme));
    }

    [TestMethod]
    public async Task The_URLs_port_is_connected_to()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(Value)));

        await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("memcached://cache:11300/get/k"), Output = new MemoryStream() });

        Assert.AreEqual(11300, connector.Targets.Single().Port);
    }

    [TestMethod]
    public async Task Data_of_d_is_stored_and_reported_as_uploaded()
    {
        var connection = new ScriptedMemcachedConnection("STORED\r\n");

        TransferResult result = await ExecuteAsync(connection, "memcached://cache/set/k", postData: "hello"u8.ToArray());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("set k 0 0 5\r\nhello\r\n", connection.WrittenText);
        Assert.AreEqual(5, result.Report!.UploadSize);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(200000)]
    public async Task An_upload_is_read_to_its_end_and_stored(int length)
    {
        var connection = new ScriptedMemcachedConnection("STORED\r\n");

        TransferResult result = await ExecuteAsync(connection, "memcached://cache/set/k", upload: new MemoryStream(Encoding.ASCII.GetBytes(new string('x', length))));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual($"set k 0 0 {length}\r\n{new string('x', length)}\r\n", connection.WrittenText);
    }

    [TestMethod]
    [DataRow(MemcachedRequestData.MaximumUploadLength, CurlExitCode.Ok, 1)]
    [DataRow(MemcachedRequestData.MaximumUploadLength + 1, CurlExitCode.SendError, 0)]
    public async Task An_upload_of_more_than_64_MiB_is_refused_with_nothing_sent(int length, CurlExitCode exitCode, int connects)
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection("STORED\r\n")));
        var context = new TransferContext { Url = CurlUrl.Parse("memcached://cache/set/k"), Output = new MemoryStream(), Upload = new MemoryStream(new byte[length]) };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(exitCode, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(connects, connector.Targets);
    }

    [TestMethod]
    public void The_request_options_understood_are_data_and_upload()
    {
        var handler = new MemcachedProtocolHandler(new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(string.Empty))));

        Assert.AreEqual(RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Credentials, handler.UnderstoodRequestOptions);
    }

    [TestMethod]
    [DataRow("memcached://cache/set/a%0d%0adelete%20k", "The memcached key in the URL is not 1 to 250 bytes without spaces or control characters")]
    [DataRow("memcached://cache/set/k?exptime=99999999999", "The value of the memcached query key exptime is not a whole number from -2147483648 to 2147483647")]
    [DataRow("memcached://cache/set/k?nosuch=1", "The memcached command set takes no query key 'nosuch'")]
    [DataRow("memcached://cache/get/k?flags=abc", "The memcached command get takes no query key 'flags'")]
    [DataRow("memcached://cache/fetch/k", "No memcached command found in the URL")]
    public async Task A_bad_URL_is_refused_naming_what_is_wrong_with_nothing_sent(string url, string message)
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(string.Empty)));

        TransferResult result = await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() });

        Assert.AreEqual((CurlExitCode.UrlMalformat, message), (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("memcached://cache/get/two%20words", null, CurlExitCode.UrlMalformat)]
    [DataRow("memcached://cache/fetch/k", null, CurlExitCode.UrlMalformat)]
    [DataRow("memcached://cache/get/k?colour=red", null, CurlExitCode.UrlMalformat)]
    [DataRow("memcached://cache", null, CurlExitCode.UrlMalformat)]
    [DataRow("memcached://cache/set/", "x", CurlExitCode.UrlMalformat)]
    [DataRow("memcached://cache/set/k", null, CurlExitCode.FailedInit)]
    [DataRow("memcached://cache/get/k", "x", CurlExitCode.FailedInit)]
    [DataRow("memcached://cache/get/k", "", CurlExitCode.FailedInit)]
    public async Task A_bad_URL_or_wrong_data_ends_before_connecting(string url, string? data, CurlExitCode exitCode)
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(string.Empty)));
        ReadOnlyMemory<byte>? postData = data is null ? null : (ReadOnlyMemory<byte>?)Encoding.UTF8.GetBytes(data);
        var context = new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), PostData = postData };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(exitCode, result.ExitCode, result.ErrorMessage);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task Credentials_that_cannot_be_sent_are_exit_67_before_connecting()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(string.Empty)));
        var context = new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new MemoryStream(), Credentials = new NetworkCredential("a", "two words") };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow(false, "version\r\nget k\r\n")]
    [DataRow(true, "get k\r\n")]
    public async Task The_login_is_asked_about_only_on_a_new_connection(bool isReused, string sent)
    {
        var connection = new ScriptedMemcachedConnection((isReused ? string.Empty : "VERSION 1.6.39\r\n") + Value);
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(connection, timings: null, isReused: isReused));
        var context = new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new MemoryStream(), Credentials = new NetworkCredential("a", "b") };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(sent, connection.WrittenText);
        Assert.AreEqual("memcached a", connector.Targets.Single().PoolScheme);
    }

    [TestMethod]
    public async Task A_connection_lost_while_logging_in_is_exit_56()
    {
        var connection = new ScriptedMemcachedConnection(string.Empty) { FailsReads = true };
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(connection));
        var context = new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new MemoryStream(), Credentials = new NetworkCredential("a", "b") };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.IsFalse(connection.IsMarkedReusable);
    }

    [TestMethod]
    public async Task Memcacheds_connects_with_TLS_on_port_11211()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(Value)));

        await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("MEMCACHEDS://cache/get/k"), Output = new MemoryStream() });

        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual((11211, true, "memcacheds"), (target.Port, target.UseTls, target.PoolScheme));
    }

    [TestMethod]
    public async Task Ssl_reqd_is_refused()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(string.Empty)));
        var context = new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new MemoryStream(), SslLevel = TransportSecurityLevel.Required };

        TransferResult result = await ExecuteAsync(connector, context);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow("END\r\n", CurlExitCode.RemoteFileNotFound, true)]
    [DataRow("END\r\nmore", CurlExitCode.RemoteFileNotFound, false)]
    [DataRow("SERVER_ERROR busy\r\n", CurlExitCode.WeirdServerReply, false)]
    [DataRow("CLIENT_ERROR unauthenticated\r\n", CurlExitCode.LoginDenied, false)]
    [DataRow("VALUE k 0 2\r\nh", CurlExitCode.RecvError, false)]
    public async Task A_failure_writes_nothing_and_keeps_the_connection_only_after_a_whole_expected_reply(string reply, CurlExitCode exitCode, bool kept)
    {
        var connection = new ScriptedMemcachedConnection(reply);
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(
            new ScriptedMemcachedConnector(ConnectResult.Connected(connection)),
            new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = output });

        Assert.AreEqual(exitCode, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
        Assert.AreEqual(kept, connection.IsMarkedReusable);
    }

    [TestMethod]
    public async Task Control_characters_of_the_servers_text_are_escaped()
    {
        TransferResult result = await ExecuteAsync(new ScriptedMemcachedConnection("SERVER_ERROR \u001b[2J\r\n"), "memcached://cache/flush_all");

        Assert.IsFalse(result.ErrorMessage!.Contains('\u001b'));
        StringAssert.Contains(result.ErrorMessage, "SERVER_ERROR", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_failed_send_is_exit_55_and_a_failed_receive_exit_56()
    {
        TransferResult send = await ExecuteAsync(new ScriptedMemcachedConnection(string.Empty) { FailsWrites = true }, "memcached://cache/version");
        TransferResult receive = await ExecuteAsync(new ScriptedMemcachedConnection(string.Empty) { FailsReads = true }, "memcached://cache/version");

        Assert.AreEqual(CurlExitCode.SendError, send.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, receive.ExitCode);
    }

    [TestMethod]
    public async Task An_output_that_cannot_be_written_is_exit_23()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(Value)));

        TransferResult result = await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new ThrowingStream() });

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task A_value_over_max_filesize_is_exit_63()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Connected(new ScriptedMemcachedConnection(Value)));

        TransferResult result = await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("memcached://cache/get/k"), Output = new MemoryStream(), MaxFileSize = 1 });

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
    }

    [TestMethod]
    public async Task A_connect_failure_is_passed_on()
    {
        var connector = new ScriptedMemcachedConnector(ConnectResult.Refused("Failed to connect"));

        TransferResult result = await ExecuteAsync(connector, new TransferContext { Url = CurlUrl.Parse("memcached://cache/version"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsConnectionRefused);
        Assert.AreEqual("Failed to connect", result.ErrorMessage);
    }

    [TestMethod]
    public void The_extension_describes_and_creates_the_memcached_scheme()
    {
        var services = new ProtocolHandlerServices(new ScriptedMemcachedConnector(ConnectResult.Refused("no")), null!, null!, null!);

        IProtocolHandler handler = MemcachedExtension.CreateHandler(services);

        CollectionAssert.AreEqual(new[] { "memcached", "memcacheds" }, handler.SupportedSchemes.ToArray());
        CollectionAssert.AreEqual(new[] { "memcached", "memcacheds" }, MemcachedExtension.Description.Schemes.ToArray());
    }

    private static Task<TransferResult> ExecuteAsync(ScriptedMemcachedConnection connection, string url, byte[]? postData = null, Stream? upload = null) =>
        ExecuteAsync(
            new ScriptedMemcachedConnector(ConnectResult.Connected(connection)),
            new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), PostData = postData is null ? null : (ReadOnlyMemory<byte>?)postData, Upload = upload });

    private static async Task<TransferResult> ExecuteAsync(ScriptedMemcachedConnector connector, TransferContext context) =>
        await new MemcachedProtocolHandler(connector).ExecuteAsync(context);

    private sealed class ThrowingStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("closed");
    }
}
