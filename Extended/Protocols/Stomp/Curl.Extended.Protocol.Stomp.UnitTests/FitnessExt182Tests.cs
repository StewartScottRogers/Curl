using System.Net;
using System.Text;
using Curl.Core;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp;

/// <summary>Pins EXT-182 (BL-6587, ADR-1565): a <c>SEND</c> the broker refuses ends the transfer instead of exiting 0.</summary>
[TestClass]
public sealed class FitnessExt182Tests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    [TestMethod]
    public async Task ExecuteAsync_BrokerRefusesTheSend_EndsWithItsReasonAndNeverDisconnects()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "ERROR\nmessage:queue full\n\nmessage refused\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("STOMP server sent ERROR: queue full: message refused", result.ErrorMessage);
        Assert.IsFalse(connection.WrittenText.Any(frame => frame.StartsWith("DISCONNECT", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_Send_AsksForAReceiptNamedSend()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "ERROR\n\n\0");

        await ExecuteAsync(connection);

        StringAssert.Contains(connection.WrittenText.Single(frame => frame.StartsWith("SEND", StringComparison.Ordinal)), "\nreceipt:send\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_ReceiptForAnotherFrame_EndsWithWeirdServerReply()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Unexpected STOMP RECEIPT frame", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionEndsAfterTheSend_EndsWithRecvError()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying(Connected));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BrokerConfirmsTheSend_DisconnectsAndExitsOk()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:send\n\n\0", "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BrokerAnswersTheSendWithNothing_EndsWithExit28NamingTheMissingReceipt_Adr1606()
    {
        ExpiringTimeProvider clock = new();
        SilentBrokerConnection connection = new(clock);

        TransferResult result = await ExecuteAsync(connection, clock);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("STOMP broker sent no receipt for the SEND: the message may not have been stored", result.ErrorMessage);
        Assert.AreEqual(TimeSpan.FromSeconds(5), clock.RequestedDelay);
    }

    [TestMethod]
    public async Task ExecuteAsync_CallerCancelsWhileWaitingForTheReceipt_DoesNotReportAMissingReceipt()
    {
        using CancellationTokenSource cancel = new();
        ExpiringTimeProvider clock = new();
        SilentBrokerConnection connection = new(clock, cancel);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await ExecuteAsync(connection, clock, cancel.Token));
    }

    [TestMethod]
    public async Task ExecuteAsync_ReceiptArrivesInTime_DisconnectWaitIsNotBoundedByTheSendTimeout()
    {
        ExpiringTimeProvider clock = new();
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:send\n\n\0", "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection, clock);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    private static ValueTask<TransferResult> ExecuteAsync(IConnection connection, TimeProvider? clock = null, CancellationToken cancellationToken = default) =>
        new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("stomp://broker/queue/a"),
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("hi"),
            TimeProvider = clock ?? TimeProvider.System,
            CancellationToken = cancellationToken,
        });

    /// <summary>A clock whose timers fire only when the silent broker is asked for the frame the timer bounds.</summary>
    private sealed class ExpiringTimeProvider : TimeProvider
    {
        private readonly List<TimerCallback> callbacks = [];

        public TimeSpan RequestedDelay { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            RequestedDelay = dueTime;
            callbacks.Add(_ => callback(state));
            return new NoOpTimer();
        }

        public void Expire()
        {
            foreach (TimerCallback callback in callbacks)
            {
                callback(null);
            }
        }

        private sealed class NoOpTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    /// <summary>A broker that accepts the CONNECT and then never answers: its read waits for the token, and fires the receipt timer first.</summary>
    private sealed class SilentBrokerConnection(ExpiringTimeProvider clock, CancellationTokenSource? cancelOnRead = null) : IConnection
    {
        private bool connectedSent;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!connectedSent)
            {
                connectedSent = true;
                byte[] frame = Encoding.UTF8.GetBytes(Connected);
                frame.CopyTo(buffer);
                return frame.Length;
            }

            if (cancelOnRead is null)
            {
                clock.Expire();
            }
            else
            {
                await cancelOnRead.CancelAsync();
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
