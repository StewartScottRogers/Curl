using System.Net;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// memcached's login through the command line. The TLS handshake of <c>memcacheds://</c> is checked against a real one in
/// Curl.Conformance.Extended.UnitTests.
/// </summary>
[TestClass]
public sealed class MemcachedsCommandLineTests
{
    private const string Value = "VALUE k 0 1\r\nv\r\nEND\r\n";

    private const string Wanted = "CLIENT_ERROR unauthenticated\r\n";

    private const string Login = "version\r\nset auth 0 0 12\r\nalice s3cret\r\n";

    private static async Task<(int ExitCode, string Output, string Error, LoginServer Server)> RunAsync(string[] replies, params string[] arguments)
    {
        LoginServer server = new(replies);
        using MemoryStream output = new();
        using MemoryStream error = new();
        int exitCode = await InProcessCurl.RunAsync(arguments, output, error, Stream.Null, server, server, server);
        return (exitCode, Encoding.UTF8.GetString(output.ToArray()), Encoding.UTF8.GetString(error.ToArray()), server);
    }

    [TestMethod]
    [DataRow("-u", "alice:s3cret", "memcached://cache/get/k")]
    [DataRow("-s", "-S", "memcached://alice:s3cret@cache/get/k")]
    public async Task RunAsync_ServerWantsALogin_LogsInThenSendsTheCommand(string option, string value, string url)
    {
        var run = await RunAsync([Wanted, "STORED\r\n", Value], option, value, url);

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual("v", run.Output);
        Assert.AreEqual(Login + "get k\r\n", run.Server.SentText);
    }

    [TestMethod]
    public async Task RunAsync_ServerNeedsNoLogin_NeverSendsThePassword()
    {
        var run = await RunAsync(["VERSION 1.6.39\r\n", Value], "-u", "alice:s3cret", "memcached://cache/get/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual("version\r\nget k\r\n", run.Server.SentText);
    }

    [TestMethod]
    public async Task RunAsync_UserAndPasswordInTheUrl_LogInAsUDoes()
    {
        var run = await RunAsync([Wanted, "STORED\r\n", Value], "memcached://alice:s3cret@cache/get/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual(Login + "get k\r\n", run.Server.SentText);
    }

    [TestMethod]
    public async Task RunAsync_SeveralUrls_AsksOnceForTheConnection()
    {
        var run = await RunAsync([Wanted, "STORED\r\n", Value, Value], "-u", "alice:s3cret", "memcached://cache/get/k", "memcached://cache/get/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual(Login + "get k\r\nget k\r\n", run.Server.SentText);
        Assert.AreEqual(1, run.Server.Connections);
    }

    [TestMethod]
    [DataRow("-v", "-")]
    [DataRow("--trace", "-")]
    [DataRow("--trace-ascii", "-")]
    public async Task RunAsync_Tracing_NeverShowsThePassword(string option, string target)
    {
        string[] trace = option == "-v" ? [option] : [option, target];
        foreach (string verdict in new[] { "STORED\r\n", "CLIENT_ERROR authentication failure\r\n" })
        {
            var run = await RunAsync([Wanted, verdict, Value], [.. trace, "-u", "alice:s3cret", "memcached://cache/get/k"]);

            Assert.IsFalse(run.Output.Contains("s3cret", StringComparison.Ordinal), run.Output);
            Assert.IsFalse(run.Error.Contains("s3cret", StringComparison.Ordinal), run.Error);
        }
    }

    [TestMethod]
    [DataRow("alice:", "memcached://cache/get/k")]
    [DataRow(":s3cret", "memcached://cache/get/k")]
    [DataRow("alice:two words", "memcached://cache/get/k")]
    [DataRow("al\tice:s3cret", "memcacheds://cache/get/k")]
    [DataRow("unused", "memcached://al%20ice:s3cret@cache/get/k")]
    public async Task RunAsync_CredentialsThatCannotBeSent_AreExit67BeforeConnecting(string user, string url)
    {
        var run = await RunAsync([], user == "unused" ? ["-sS", url] : ["-sS", "-u", user, url]);

        Assert.AreEqual(67, run.ExitCode, run.Error);
        Assert.AreEqual(0, run.Server.Connections);
    }

    /// <summary>A server that answers each request with the next of its replies and records what is sent.</summary>
    private sealed class LoginServer(string[] replies) : ITcpDialer, IDnsResolver, IDatagramConnector
    {
        private readonly MemoryStream sent = new();
        private readonly Queue<byte[]> pending = new(replies.Select(Encoding.UTF8.GetBytes));

        public int Connections { get; private set; }

        public string SentText => Encoding.UTF8.GetString(sent.ToArray());

        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Connections++;
            return ValueTask.FromResult(new DialedTcpConnection(new Connection(this), new IPEndPoint(IPAddress.Loopback, 50000)));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No datagram is sent.");

        private sealed class Connection(LoginServer server) : IConnection
        {
            private byte[] current = [];
            private int offset;

            public bool IsSecure => false;

            public EndPoint? RemoteEndPoint => null;

            public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
            {
                int length = Math.Min(current.Length - offset, buffer.Length);
                current.AsSpan(offset, length).CopyTo(buffer.Span);
                offset += length;
                return ValueTask.FromResult(length);
            }

            public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
            {
                server.sent.Write(buffer.Span);
                if (server.pending.TryDequeue(out byte[]? reply))
                {
                    current = reply;
                    offset = 0;
                }

                return ValueTask.CompletedTask;
            }

            public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
