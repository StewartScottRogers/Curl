using System.Text;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Redis.Client;

/// <summary>A server that accepts <c>HELLO 3</c> unauthenticated but refuses the command with <c>NOAUTH</c> is a refused login (exit 67).</summary>
[TestClass]
public sealed class RedisNoauthOnCommandExitCodeTests
{
    private const string HelloReply = "%1\r\n$5\r\nproto\r\n:3\r\n";

    [TestMethod]
    [DataRow("redis://cache/PING", "-NOAUTH Authentication required.\r\n", CurlExitCode.LoginDenied)]
    [DataRow("redis://cache/PING", "-WRONGPASS invalid password\r\n", CurlExitCode.LoginDenied)]
    [DataRow("redis://cache/PING", "-ERR unknown command\r\n", CurlExitCode.WeirdServerReply)]
    public async Task ExecuteAsync_CommandAnsweredWithError_ExitsByTheErrorKind(string url, string reply, CurlExitCode expected)
    {
        TransferResult result = await RunAsync(url, HelloReply, reply);

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual($"Redis server answered PING with error: {reply.TrimEnd()[1..]}", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_SelectAnsweredWithNoauth_ExitsWithLoginDenied()
    {
        TransferResult result = await RunAsync("redis://cache/3/GET/k", HelloReply, "-NOAUTH Authentication required.\r\n");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
    }

    private static async Task<TransferResult> RunAsync(string url, params string[] chunks)
    {
        ScriptedRedisConnection connection = ScriptedRedisConnection.Replaying(chunks);
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream() };
        return await new RedisProtocolHandler(new ScriptedRedisConnector(ConnectResult.Connected(connection))).ExecuteAsync(context);
    }
}
