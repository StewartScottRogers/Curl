using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>The syslog extension through the whole command line (BL-7397), against a collector that records what it is sent.</summary>
[TestClass]
public sealed class SyslogCommandLineTests
{
    private const string Fixed = "host=web1&time=2026-12-25T10:00:00Z";
    private const string Lines = "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - one46 <13>1 2026-12-25T10:00:00Z web1 curl - - - two";

    private static async Task<(int ExitCode, string Output, string Error, RecordingCollector Collector)> RunAsync(string standardInput, params string[] arguments)
    {
        RecordingCollector collector = new();
        using MemoryStream output = new();
        using MemoryStream error = new();
        using MemoryStream input = new(Encoding.UTF8.GetBytes(standardInput));
        int exitCode = await InProcessCurl.RunAsync(arguments, output, error, input, collector, collector, collector);
        return (exitCode, Encoding.UTF8.GetString(output.ToArray()), Encoding.UTF8.GetString(error.ToArray()), collector);
    }

    [TestMethod]
    [DataRow("syslog://collector/", "")]
    [DataRow("syslog://collector", "")]
    [DataRow("syslog://collector/?", "")]
    [DataRow("syslog://collector/?" + Fixed, Lines)]
    [DataRow("SYSLOG://collector?" + Fixed, Lines)]
    public async Task RunAsync_UploadOfAFile_DoesNotAddItsNameToTheUrl(string url, string expected)
    {
        string directory = Path.Combine(Path.GetTempPath(), "curl-bl7397-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "lines.txt");
        File.WriteAllBytes(file, "one\r\n\ntwo\n"u8.ToArray());
        try
        {
            (int exitCode, string output, string error, RecordingCollector collector) =
                await RunAsync(string.Empty, "-sS", "-T", file, "--syslog-transport", "tcp", url);

            Assert.AreEqual(0, exitCode, error);
            Assert.AreEqual(string.Empty, output);
            if (expected.Length > 0)
            {
                Assert.AreEqual(expected, collector.StreamText);
            }
            else
            {
                StringAssert.EndsWith(collector.StreamText, " curl - - - two", StringComparison.Ordinal);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task RunAsync_UploadOfStandardInput_SendsOneMessageForEachLine()
    {
        (int exitCode, string output, string error, RecordingCollector collector) =
            await RunAsync("one\ntwo", "-sS", "-T", "-", "--syslog-transport", "tcp", "syslog://collector/?" + Fixed);

        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual(string.Empty, output);
        Assert.AreEqual(Lines, collector.StreamText);
        Assert.IsTrue(collector.IsSendingShutDown);
    }

    [TestMethod]
    [DataRow("hello", "<13>1 2026-12-25T10:00:00Z web1 curl - - - hello")]
    [DataRow("", "<13>1 2026-12-25T10:00:00Z web1 curl - - -")]
    public async Task RunAsync_Data_SendsOneDatagramByDefault(string data, string message)
    {
        (int exitCode, string output, string error, RecordingCollector collector) =
            await RunAsync(string.Empty, "-sS", "-d", data, "syslog://collector/?" + Fixed);

        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual(string.Empty, output);
        CollectionAssert.AreEqual(new[] { message }, collector.Datagrams);
        Assert.AreEqual(514, collector.Port);
    }

    [TestMethod]
    [DataRow(2, "-sS", "syslog://c/")]
    [DataRow(2, "-sS", "-d", "x", "--syslog-transport", "sctp", "syslog://c/")]
    [DataRow(4, "-sS", "-d", "x", "-u", "name:secret", "syslog://c/")]
    [DataRow(4, "-sS", "-d", "x", "syslog://name:secret@c/")]
    [DataRow(3, "-sS", "-d", "x", "syslog://c/?colour=red")]
    [DataRow(64, "-sS", "-d", "x", "--ssl-reqd", "syslog://c/")]
    public async Task RunAsync_Refused_EndsWithItsExitCodeAndSendsNothing(int expected, params string[] arguments)
    {
        (int exitCode, _, string error, RecordingCollector collector) = await RunAsync(string.Empty, arguments);

        Assert.AreEqual(expected, exitCode, error);
        Assert.IsEmpty(collector.Datagrams);
        Assert.AreEqual(string.Empty, collector.StreamText);
    }

    private sealed class RecordingCollector : ITcpDialer, IDnsResolver, IDatagramConnector
    {
        private readonly MemoryStream stream = new();

        public List<string> Datagrams { get; } = [];

        public int Port { get; private set; }

        public string StreamText => Encoding.UTF8.GetString(stream.ToArray());

        public bool IsSendingShutDown { get; private set; }

        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new DialedTcpConnection(new Connection(this), new IPEndPoint(IPAddress.Loopback, 50000)));

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Port = port;
            return ValueTask.FromResult(DatagramOpenResult.Opened(new Channel(Datagrams)));
        }

        private sealed class Channel(List<string> datagrams) : IDatagramChannel
        {
            public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 514);

            public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
            {
                datagrams.Add(Encoding.UTF8.GetString(datagram.Span));
                return ValueTask.CompletedTask;
            }

            public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
                throw new SocketException((int)SocketError.OperationNotSupported);

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        private sealed class Connection(RecordingCollector collector) : IConnection
        {
            public bool IsSecure => false;

            public EndPoint? RemoteEndPoint => null;

            public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

            public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
            {
                collector.stream.Write(buffer.Span);
                return ValueTask.CompletedTask;
            }

            public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
            {
                collector.IsSendingShutDown = true;
                return ValueTask.CompletedTask;
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
