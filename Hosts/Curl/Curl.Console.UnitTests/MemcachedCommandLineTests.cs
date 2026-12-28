using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

[TestClass]
public sealed class MemcachedCommandLineTests
{
    private const string Value = "VALUE k 0 4\r\n\0a\r\n\r\nEND\r\n";

    private static async Task<(int ExitCode, byte[] Output, string Error, ScriptedServer Server)> RunAsync(ScriptedServer server, byte[] standardInput, params string[] arguments)
    {
        using MemoryStream output = new();
        using MemoryStream error = new();
        using MemoryStream input = new(standardInput);
        int exitCode = await InProcessCurl.RunAsync(arguments, output, error, input, server, server, server);
        return (exitCode, output.ToArray(), Encoding.UTF8.GetString(error.ToArray()), server);
    }

    private static Task<(int ExitCode, byte[] Output, string Error, ScriptedServer Server)> RunAsync(string replies, params string[] arguments) =>
        RunAsync(new ScriptedServer(replies), [], arguments);

    [TestMethod]
    public async Task RunAsync_Get_WritesTheValueExactlyAndConnectsToPort11211()
    {
        var run = await RunAsync(Value, "-sS", "memcached://cache/get/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        CollectionAssert.AreEqual("\0a\r\n"u8.ToArray(), run.Output);
        Assert.AreEqual("get k\r\n", run.Server.SentText);
        Assert.AreEqual(11211, run.Server.Port);
    }

    [TestMethod]
    public async Task RunAsync_SeveralUrlsForOneServer_UseOneConnectionInOrder()
    {
        var run = await RunAsync("STORED\r\nVALUE k 0 1\r\nx\r\nEND\r\n", "-sS", "-d", "x", "memcached://cache/set/k", "--next", "-sS", "memcached://cache/get/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual("set k 0 0 1\r\nx\r\nget k\r\n", run.Server.SentText);
        Assert.AreEqual("STORED\nx", Encoding.UTF8.GetString(run.Output));
        Assert.AreEqual(1, run.Server.Connections);
    }

    [TestMethod]
    public async Task RunAsync_OutputFile_HoldsTheValueExactly()
    {
        string directory = Directory.CreateTempSubdirectory("curl-bl7450-").FullName;
        try
        {
            string file = Path.Combine(directory, "value.bin");

            var run = await RunAsync(Value, "-sS", "-o", file, "memcached://cache/get/k");

            Assert.AreEqual(0, run.ExitCode, run.Error);
            CollectionAssert.AreEqual("\0a\r\n"u8.ToArray(), File.ReadAllBytes(file));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("hello", "set k 0 0 5\r\nhello\r\n")]
    [DataRow("", "set k 0 0 0\r\n\r\n")]
    public async Task RunAsync_Data_IsStoredExactly(string data, string sent)
    {
        var run = await RunAsync("STORED\r\n", "-sS", "-d", data, "memcached://cache/set/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual(sent, run.Server.SentText);
    }

    [TestMethod]
    public async Task RunAsync_UploadOfStandardInput_StoresItsBytes()
    {
        var run = await RunAsync(new ScriptedServer("STORED\r\n"), "one\r\n\ntwo\n"u8.ToArray(), "-sS", "-T", "-", "memcached://cache/set/k");

        Assert.AreEqual(0, run.ExitCode, run.Error);
        Assert.AreEqual("set k 0 0 10\r\none\r\n\ntwo\n\r\n", run.Server.SentText);
    }

    [TestMethod]
    [DataRow("memcached://cache/set/k", "set k 0 0 3\r\nabc\r\n")]
    [DataRow("memcached://cache/set/", "set value 0 0 3\r\nabc\r\n")]
    public async Task RunAsync_UploadOfAFile_StoresItsBytesAndNamesAKeylessUrlAfterIt(string url, string sent)
    {
        string directory = Directory.CreateTempSubdirectory("curl-bl7450-").FullName;
        try
        {
            string file = Path.Combine(directory, "value");
            File.WriteAllBytes(file, "abc"u8.ToArray());

            var run = await RunAsync("STORED\r\n", "-sS", "-T", file, url);

            Assert.AreEqual(0, run.ExitCode, run.Error);
            Assert.AreEqual(sent, run.Server.SentText);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(3, "-sS", "memcached://cache/get/two%20words")]
    [DataRow(3, "-sS", "memcached://cache/set/k?exptime=4294967296", "-d", "x")]
    [DataRow(2, "-sS", "memcached://cache/set/k")]
    [DataRow(2, "-sS", "-d", "x", "memcached://cache/get/k")]
    [DataRow(3, "-sS", "memcached://cache/bump/k")]
    [DataRow(3, "-sS", "-d", "x", "memcached://cache/set/")]
    public async Task RunAsync_Refused_EndsWithItsExitCodeAndSendsNothing(int expected, params string[] arguments)
    {
        var run = await RunAsync(string.Empty, arguments);

        Assert.AreEqual(expected, run.ExitCode, run.Error);
        Assert.AreEqual(0, run.Server.Connections);
        Assert.IsEmpty(run.Output);
    }

    [TestMethod]
    [DataRow("END\r\n", 78)]
    [DataRow("VALUE k 0 4\r\nab", 56)]
    [DataRow("", 56)]
    public async Task RunAsync_Failure_WritesNothingToStandardOutput(string reply, int expected)
    {
        var run = await RunAsync(reply, "-sS", "memcached://cache/get/k");

        Assert.AreEqual(expected, run.ExitCode, run.Error);
        Assert.IsEmpty(run.Output);
    }

    [TestMethod]
    [DataRow(true, false, 6)]
    [DataRow(false, true, 7)]
    public async Task RunAsync_UnreachableServer_EndsWithCurlsExitCode(bool unresolvable, bool refused, int expected)
    {
        var run = await RunAsync(new ScriptedServer(string.Empty) { IsUnresolvable = unresolvable, IsRefused = refused }, [], "-sS", "memcached://cache/version");

        Assert.AreEqual(expected, run.ExitCode, run.Error);
    }

    [TestMethod]
    public async Task RunAsync_ExtensionsOff_RefusesTheSchemeAsUnsupported()
    {
        ScriptedServer server = new(Value);
        using MemoryStream output = new();
        using MemoryStream error = new();

        int exitCode = await InProcessCurl.RunAsync(
            ["-sS", "memcached://cache/get/k"], output, error, Stream.Null, server, server, server,
            name => name == "CURL_EXTENSIONS" ? "0" : null);

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual(0, server.Connections);
    }

    [TestMethod]
    public async Task RunAsync_AiHelp_NamesTheSchemeAndItsCommands()
    {
        var run = await RunAsync(string.Empty, "--ai-help", "extensions");

        string help = Encoding.UTF8.GetString(run.Output);
        Assert.Contains("memcached://", help);
        Assert.Contains("memcacheds://", help);
        Assert.Contains("-u", help);
        Assert.Contains("/flush_all", help);
    }

    /// <summary>A server that hands out its replies, one at a time as each request arrives, and records what is sent.</summary>
    private sealed class ScriptedServer(string replies) : ITcpDialer, IDnsResolver, IDatagramConnector
    {
        private readonly MemoryStream sent = new();
        private readonly Queue<byte[]> pending = new(Split(replies));

        public bool IsUnresolvable { get; init; }

        public bool IsRefused { get; init; }

        public int Connections { get; private set; }

        public int Port { get; private set; }

        public string SentText => Encoding.UTF8.GetString(sent.ToArray());

        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>(IsUnresolvable ? [] : [IPAddress.Loopback]);

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            if (IsRefused)
            {
                throw new SocketException((int)SocketError.ConnectionRefused);
            }

            Connections++;
            Port = endPoint.Port;
            return ValueTask.FromResult(new DialedTcpConnection(new Connection(this), new IPEndPoint(IPAddress.Loopback, 50000)));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No datagram is sent.");

        // Each command's reply ends where the next begins: after "STORED\r\n" or "END\r\n".
        private static IEnumerable<byte[]> Split(string replies)
        {
            if (replies.StartsWith("STORED\r\n", StringComparison.Ordinal) && replies.Length > 8)
            {
                return [Encoding.UTF8.GetBytes(replies[..8]), Encoding.UTF8.GetBytes(replies[8..])];
            }

            return replies.Length == 0 ? [] : [Encoding.UTF8.GetBytes(replies)];
        }

        private sealed class Connection(ScriptedServer server) : IConnection
        {
            private byte[] current = [];
            private int offset;

            public bool IsSecure => false;

            public EndPoint? RemoteEndPoint => null;

            public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
            {
                if (offset == current.Length && server.pending.TryDequeue(out byte[]? next))
                {
                    current = next;
                    offset = 0;
                }

                int length = Math.Min(current.Length - offset, buffer.Length);
                current.AsSpan(offset, length).CopyTo(buffer.Span);
                offset += length;
                return ValueTask.FromResult(length);
            }

            public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
            {
                server.sent.Write(buffer.Span);
                return ValueTask.CompletedTask;
            }

            public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
