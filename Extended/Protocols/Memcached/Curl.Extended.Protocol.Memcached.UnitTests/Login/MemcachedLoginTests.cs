using System.Net;
using Curl.Extended.Protocol.Memcached.Client;
using Curl.Extended.Protocol.Memcached.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Login;

[TestClass]
public sealed class MemcachedLoginTests
{
    private const string Question = "version\r\n";

    private const string Login = "set auth 0 0 12\r\nalice s3cret\r\n";

    private static readonly NetworkCredential Alice = new("alice", "s3cret");

    [TestMethod]
    public async Task A_server_that_wants_a_login_gets_it()
    {
        ScriptedMemcachedConnection connection = new("CLIENT_ERROR unauthenticated\r\nSTORED\r\n");

        await RunAsync(connection, Alice);

        Assert.AreEqual(Question + Login, connection.WrittenText);
    }

    [TestMethod]
    public async Task A_server_that_needs_no_login_never_gets_the_password()
    {
        ScriptedMemcachedConnection connection = new("VERSION 1.6.39\r\n");

        await RunAsync(connection, Alice);

        Assert.AreEqual(Question, connection.WrittenText);
    }

    [TestMethod]
    [DataRow("ERROR")]
    [DataRow("CLIENT_ERROR bad command line format")]
    [DataRow("SERVER_ERROR busy")]
    [DataRow("STORED")]
    [DataRow("VERSION")]
    [DataRow("")]
    public async Task Any_other_answer_ends_the_transfer_with_the_password_unsent(string answer)
    {
        ScriptedMemcachedConnection connection = new(answer + "\r\n");

        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(async () => await RunAsync(connection, Alice));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
        Assert.AreEqual(Question, connection.WrittenText);
    }

    [TestMethod]
    [DataRow("CLIENT_ERROR authentication failure")]
    [DataRow("CLIENT_ERROR s3cret is wrong")]
    public async Task A_refused_login_is_exit_67_without_the_servers_text(string verdict)
    {
        ScriptedMemcachedConnection connection = new("CLIENT_ERROR unauthenticated\r\n" + verdict + "\r\n");

        MemcachedReplyException failure = await Assert.ThrowsExactlyAsync<MemcachedReplyException>(async () => await RunAsync(connection, Alice));

        Assert.AreEqual(CurlExitCode.LoginDenied, failure.ExitCode);
        Assert.IsFalse(failure.Message.Contains("s3cret", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("alice", "s3cret", true)]
    [DataRow("", "s3cret", false)]
    [DataRow("alice", "", false)]
    [DataRow("al ice", "s3cret", false)]
    [DataRow("alice", "s3\ncret", false)]
    [DataRow("alice", "s3\u007fcret", false)]
    public void Only_a_non_empty_single_word_can_be_sent(string userName, string password, bool expected) =>
        Assert.AreEqual(expected, MemcachedLogin.CanSend(new NetworkCredential(userName, password)));

    [TestMethod]
    public void The_logins_length_counts_bytes()
    {
        byte[] request = MemcachedLogin.RequestFor(new NetworkCredential("é", "x"));

        CollectionAssert.AreEqual("set auth 0 0 4\r\né x\r\n"u8.ToArray(), request);
    }

    private static async Task RunAsync(IConnection connection, NetworkCredential credentials) =>
        await MemcachedLogin.RunAsync(connection, new MemcachedReplyReader(connection, CancellationToken.None), credentials, CancellationToken.None);
}
