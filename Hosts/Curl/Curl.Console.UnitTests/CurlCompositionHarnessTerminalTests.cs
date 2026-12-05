using System.Net;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins the conformance harness's runner, the dialing overload of <c>CurlComposition.CreateRunner</c>,
/// with standard output as a terminal (BL-6300): off Windows that terminal renders bold, so <c>-i</c> header lines are styled
/// as curl's debug build styles them under <c>CURL_ISATTY</c> on Linux (upstream test1689); on Windows they are not.
/// </summary>
[TestClass]
public sealed class CurlCompositionHarnessTerminalTests
{
    private const string Head = "HTTP/1.1 301 Moved Permanently\r\nLocation: next\r\n\r\n";

    private const string StyledHead =
        "HTTP/1.1 301 Moved Permanently\r\n"
        + "\e[1mLocation\e[0m: \e]8;;http://site.example:47114/d/next\e\\next\r\n\e]8;;\e\\\r\n";

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task CreateRunner_WithStandardOutputAsATerminalOffWindows_StylesTheIncludedHeaderLines()
    {
        string standardOutput = await RunIncludeAsync(standardOutputIsTerminal: true);

        Assert.AreEqual(StyledHead, standardOutput);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task CreateRunner_WithStandardOutputAsATerminalOnWindows_WritesTheIncludedHeaderLinesUnstyled()
    {
        string standardOutput = await RunIncludeAsync(standardOutputIsTerminal: true);

        Assert.AreEqual(Head, standardOutput);
    }

    [TestMethod]
    public async Task CreateRunner_WithStandardOutputNotATerminal_WritesTheIncludedHeaderLinesUnstyled()
    {
        string standardOutput = await RunIncludeAsync(standardOutputIsTerminal: false);

        Assert.AreEqual(Head, standardOutput);
    }

    private static async Task<string> RunIncludeAsync(bool standardOutputIsTerminal)
    {
        MemoryStream standardOutput = new();
        await CurlComposition.CreateRunner(
                standardOutput,
                new MemoryStream(),
                new MemoryStream(),
                new RedirectAnsweringTcpDialer(),
                new FixedDnsResolver(),
                new NoDatagramConnector(),
                standardOutputIsTerminal: standardOutputIsTerminal)
            .RunAsync(["-s", "-i", "http://site.example:47114/d/a"]);
        return Encoding.Latin1.GetString(standardOutput.ToArray());
    }

    /// <summary>A dialer whose every connection answers one 301 with a relative <c>Location</c>.</summary>
    private sealed class RedirectAnsweringTcpDialer : ITcpDialer
    {
        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new DialedTcpConnection(new AnsweringConnection(Encoding.ASCII.GetBytes(Head)), new IPEndPoint(IPAddress.Loopback, 50000)));

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");
    }

    /// <summary>A connection that reads back its reply and swallows what is written.</summary>
    private sealed class AnsweringConnection(byte[] reply) : IConnection
    {
        private ReadOnlyMemory<byte> unread = reply;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int count = Math.Min(unread.Length, buffer.Length);
            unread[..count].CopyTo(buffer);
            unread = unread[count..];
            return ValueTask.FromResult(count);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A resolver answering every name with 10.0.0.9.</summary>
    private sealed class FixedDnsResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Parse("10.0.0.9")]);
    }

    /// <summary>A datagram connector no test reaches.</summary>
    private sealed class NoDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No datagram channel is opened.");
    }
}
