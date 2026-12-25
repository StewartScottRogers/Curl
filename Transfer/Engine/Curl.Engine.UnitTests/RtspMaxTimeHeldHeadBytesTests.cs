using System.Net;
using System.Text;
using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Network;
using Curl.Console;
using Curl.Core;
using Curl.Original.Protocol.Rtsp;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7109: when <c>-m</c> passes while part of an RTSP reply head is held unread, curl 8.24.0 reports that part as a
/// header line between the timeout's text and <c>closing connection #N</c>.
/// </summary>
[TestClass]
public sealed class RtspMaxTimeHeldHeadBytesTests
{
    [TestMethod]
    public async Task PerformAsync_MaxTimePassesWithPartOfAHeadHeld_ReportsItBetweenTheTimeoutAndClosingLines()
    {
        SteppingTimeProvider clock = new();
        HeldHeadConnection server = new(Encoding.Latin1.GetBytes("RTSP/1.0 2"));
        await using ManagedEasyTransfer easy = (ManagedEasyTransfer)new ManagedCurlEngine(clock, (_, _, _) => new ProtocolDispatcher([new RtspProtocolHandler(new OneConnectionConnector(server), new NoAuthorization(), null, null, new RtspSessionState())])).CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "rtsp://h/x" },
            Transfer = new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(8) },
        };
        LineRecordingEvents events = new();
        easy.ToolEvents = new EngineToolTransferEvents(events, new EngineTransferState(), () => 0);

        Task<CurlCode> perform = easy.PerformAsync(CancellationToken.None).AsTask();
        await server.Waiting.Task;
        clock.Advance(TimeSpan.FromSeconds(8));
        CurlCode code = await perform;

        Assert.AreEqual(CurlCode.OperationTimedOut, code);
        string[] lastLines = [.. events.Lines.TakeLast(3)];
        string[] expected = ["* Operation timed out after 8000 milliseconds with 0 bytes received", "< RTSP/1.0 2", "* closing connection #0"];
        CollectionAssert.AreEqual(expected, lastLines);
    }

    /// <summary>Sends <c>held</c> in one read, then waits until the transfer is cancelled.</summary>
    private sealed class HeldHeadConnection(byte[] held) : IConnection
    {
        private bool read;

        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!read)
            {
                read = true;
                held.CopyTo(buffer);
                return held.Length;
            }

            Waiting.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class OneConnectionConnector(IConnection connection) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(connection));
    }

    private sealed class NoAuthorization : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) => null;
    }

    private sealed class LineRecordingEvents : ITransferEvents
    {
        public List<string> Lines { get; } = [];

        public void ReportInfo(string text) => Lines.Add("* " + text);

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Lines.Add("< " + Encoding.Latin1.GetString(bytes));

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
