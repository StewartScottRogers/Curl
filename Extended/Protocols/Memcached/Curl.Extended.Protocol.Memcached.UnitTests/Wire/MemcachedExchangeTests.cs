using System.Text;
using Curl.Extended.Protocol.Memcached.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>The request bytes of the specification's cases M1 to M17, and what curl writes or ends with for each reply.</summary>
[TestClass]
public sealed class MemcachedExchangeTests
{
    [TestMethod]
    [DataRow("/set/greeting", null, "hello", "set greeting 0 0 5\r\nhello\r\n", "STORED\r\n", "STORED\n", DisplayName = "M1")]
    [DataRow("/get/greeting", null, "", "get greeting\r\n", "VALUE greeting 0 5\r\nhello\r\nEND\r\n", "hello", DisplayName = "M2")]
    [DataRow("/set/caf%C3%A9", "flags=7&exptime=60", "", "set café 7 60 0\r\n\r\n", "STORED\r\n", "STORED\n", DisplayName = "M5")]
    [DataRow("/get/caf%C3%A9", null, "", "get café\r\n", "VALUE café 7 0\r\n\r\nEND\r\n", "", DisplayName = "M6")]
    [DataRow("/append/greeting", null, "\nEND", "append greeting 0 0 4\r\n\nEND\r\n", "STORED\r\n", "STORED\n", DisplayName = "M7")]
    [DataRow("/get/greeting", null, "", "get greeting\r\n", "VALUE greeting 0 9\r\nhello\nEND\r\nEND\r\n", "hello\nEND", DisplayName = "M8")]
    [DataRow("/set/visits", null, "9", "set visits 0 0 1\r\n9\r\n", "STORED\r\n", "STORED\n", DisplayName = "M9")]
    [DataRow("/incr/visits/1", null, "", "incr visits 1\r\n", "10\r\n", "10\n", DisplayName = "M10")]
    [DataRow("/decr/visits/50", null, "", "decr visits 50\r\n", "0\r\n", "0\n", DisplayName = "M11")]
    [DataRow("/touch/greeting", "exptime=-1", "", "touch greeting -1\r\n", "TOUCHED\r\n", "TOUCHED\n", DisplayName = "M13")]
    [DataRow("/delete/visits", null, "", "delete visits\r\n", "DELETED\r\n", "DELETED\n", DisplayName = "M15")]
    [DataRow("/flush_all", null, "", "flush_all\r\n", "OK\r\n", "OK\n", DisplayName = "M17")]
    [DataRow("/gat/greeting", "exptime=60", "", "gat 60 greeting\r\n", "VALUE greeting 0 2 41\r\nhi\r\nEND\r\n", "hi", DisplayName = "gat, with a cas number")]
    [DataRow("/add/k", "exptime=2592001", "v", "add k 0 2592001 1\r\nv\r\n", "STORED\r\n", "STORED\n", DisplayName = "add")]
    [DataRow("/replace/k", "flags=4294967295", "v", "replace k 4294967295 0 1\r\nv\r\n", "STORED\r\n", "STORED\n", DisplayName = "replace")]
    [DataRow("/prepend/k", null, "v", "prepend k 0 0 1\r\nv\r\n", "STORED\r\n", "STORED\n", DisplayName = "prepend")]
    [DataRow("/incr/k/1", null, "", "incr k 1\r\n", "9 \r\n", "9\n", DisplayName = "a space-padded number")]
    [DataRow("/version", null, "", "version\r\n", "VERSION 1.6.39\r\n", "VERSION 1.6.39\n", DisplayName = "version")]
    [DataRow("/stats", null, "", "stats\r\n", "STAT pid 1\r\nSTAT uptime 2\r\nEND\r\n", "STAT pid 1\nSTAT uptime 2\n", DisplayName = "stats")]
    [DataRow("/stats", null, "", "stats\r\n", "END\r\n", "", DisplayName = "no statistics")]
    public async Task A_command_sends_its_request_and_writes_its_reply(string path, string? query, string data, string request, string reply, string written)
    {
        MemcachedUrlCommand command = MemcachedUrlCommand.Parse(path, query, out _)!;

        byte[] sent = MemcachedRequestEncoding.Encode(command, Encoding.UTF8.GetBytes(data));

        Assert.AreEqual(request, Encoding.UTF8.GetString(sent));
        Assert.AreEqual(written, Encoding.UTF8.GetString(await ReadAsync(command, reply)));
        Assert.AreEqual(written, Encoding.UTF8.GetString(await ReadAsync(command, reply, readSize: 1)));
    }

    [TestMethod]
    [DataRow("/get/missing", "END\r\n", CurlExitCode.RemoteFileNotFound, DisplayName = "M3")]
    [DataRow("/add/greeting", "NOT_STORED\r\n", CurlExitCode.UploadFailed, DisplayName = "M4")]
    [DataRow("/incr/greeting/1", "CLIENT_ERROR cannot increment or decrement non-numeric value\r\n", CurlExitCode.WeirdServerReply, DisplayName = "M12")]
    [DataRow("/get/greeting", "END\r\n", CurlExitCode.RemoteFileNotFound, DisplayName = "M14")]
    [DataRow("/delete/visits", "NOT_FOUND\r\n", CurlExitCode.RemoteFileNotFound, DisplayName = "M16")]
    [DataRow("/get/greeting", "CLIENT_ERROR unauthenticated\r\n", CurlExitCode.LoginDenied, DisplayName = "L3")]
    [DataRow("/stats", "CLIENT_ERROR unauthenticated\r\n", CurlExitCode.LoginDenied)]
    [DataRow("/incr/k/1", "NOT_FOUND\r\n", CurlExitCode.RemoteFileNotFound)]
    [DataRow("/touch/k?", "NOT_FOUND\r\n", CurlExitCode.RemoteFileNotFound)]
    [DataRow("/set/k", "ERROR\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/set/k", "SERVER_ERROR object too large for cache\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/set/k", "DELETED\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/incr/k/1", "ten\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/version", "OK\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/stats", "STAT pid 1\r\nSERVER_ERROR out of memory\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "SERVER_ERROR busy\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE other 0 1\r\nv\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0\r\nv\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 1 2 3\r\nv\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 -1\r\n\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 1073741825\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 99999999999\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 1\r\nvv\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/get/k", "VALUE k 0 1\r\nv\r\nVALUE k 0 1\r\nv\r\nEND\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/set/k", "STORED\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/set/k", "\n", CurlExitCode.WeirdServerReply)]
    [DataRow("/set/k", "", CurlExitCode.RecvError)]
    [DataRow("/set/k", "STORED\r", CurlExitCode.RecvError)]
    [DataRow("/get/k", "VALUE k 0 1073741824\r\nabc", CurlExitCode.RecvError)]
    [DataRow("/get/k", "VALUE k 0 1\r\nv\r\n", CurlExitCode.RecvError)]
    [DataRow("/stats", "STAT pid 1\r\n", CurlExitCode.RecvError)]
    public async Task A_reply_that_is_not_the_commands_success_ends_with_the_specifications_exit_code(string path, string reply, CurlExitCode exitCode)
    {
        MemcachedUrlCommand command = MemcachedUrlCommand.Parse(path.TrimEnd('?'), path.EndsWith('?') ? "exptime=1" : null, out _)!;

        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(async () => await ReadAsync(command, reply));
        MemcachedReplyException byteByByte = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(async () => await ReadAsync(command, reply, readSize: 1));

        Assert.AreEqual(exitCode, failure.ExitCode);
        Assert.AreEqual(exitCode, byteByByte.ExitCode);
    }

    [TestMethod]
    public async Task The_servers_text_is_in_the_message()
    {
        MemcachedUrlCommand command = MemcachedUrlCommand.Parse("/set/k", null, out _)!;

        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(
            async () => await ReadAsync(command, "SERVER_ERROR out of memory storing object\r\n"));

        Assert.AreEqual("memcached server answered: SERVER_ERROR out of memory storing object", failure.Message);
    }

    [TestMethod]
    public async Task A_line_of_8192_bytes_is_read_and_a_longer_one_is_refused_without_waiting_for_its_end()
    {
        MemcachedUrlCommand command = MemcachedUrlCommand.Parse("/version", null, out _)!;
        string longest = "VERSION " + new string('1', MemcachedReplyReader.MaximumLineLength - 8);

        byte[] written = await ReadAsync(command, longest + "\r\n");
        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(
            async () => await ReadAsync(command, new string('x', MemcachedReplyReader.MaximumLineLength + 3)));

        Assert.AreEqual(longest + "\n", Encoding.UTF8.GetString(written));
        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
    }

    [TestMethod]
    public async Task Statistics_over_their_limit_are_refused()
    {
        MemcachedUrlCommand command = MemcachedUrlCommand.Parse("/stats", null, out _)!;
        string line = "STAT name " + new string('v', 8000) + "\r\n";

        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(
            async () => await ReadAsync(command, string.Concat(Enumerable.Repeat(line, 140)) + "END\r\n"));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
    }

    [TestMethod]
    public async Task One_reader_reads_the_replies_of_several_commands_in_turn()
    {
        var connection = new ScriptedReplyConnection("STORED\r\nVALUE k 0 1\r\nv\r\nEND\r\n");
        var reader = new MemcachedReplyReader(connection, CancellationToken.None);

        byte[] first = await MemcachedReply.ReadAsync(reader, MemcachedUrlCommand.Parse("/set/k", null, out _)!);
        byte[] second = await MemcachedReply.ReadAsync(reader, MemcachedUrlCommand.Parse("/get/k", null, out _)!);

        Assert.AreEqual("STORED\n", Encoding.UTF8.GetString(first));
        Assert.AreEqual("v", Encoding.UTF8.GetString(second));
    }

    private static async Task<byte[]> ReadAsync(MemcachedUrlCommand command, string reply, int readSize = int.MaxValue)
    {
        var reader = new MemcachedReplyReader(new ScriptedReplyConnection(reply, readSize), CancellationToken.None);
        return await MemcachedReply.ReadAsync(reader, command);
    }
}
