using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>A QUIC connect to two addresses races them (BL-7298, measured with curl 8.24.0).</summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheFirstAddressIsSilent_DialsTheSecondBesideItAfter200Ms()
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener { ServerFor = endPoint => endPoint.Address.Equals(SecondAddress) ? Server() : null };
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, resolver: new FakeDnsResolver(IPAddress.Loopback, SecondAddress));

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        clock.Advance(199);
        Assert.HasCount(1, opener.Opened);
        clock.Advance(1);
        var result = await connecting;

        await using var connection = result.Connection!;
        Assert.AreEqual(new IPEndPoint(SecondAddress, 443), connection.RemoteEndPoint);
        Assert.IsTrue(opener.Opened[0].IsDisposed);
        Assert.DoesNotContain(IsFailedToConnectLine, events.Info);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenBothAddressesAreSilentAtTheConnectTimeout_WritesTheTimeoutOnce()
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, resolver: new FakeDnsResolver(IPAddress.Loopback, SecondAddress), connectTimeout: TimeSpan.FromSeconds(1));

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        var result = await AdvanceUntilDoneAsync(clock, connecting);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
        Assert.AreEqual(1, events.Info.Count(line => line.StartsWith("Connection timeout after ", StringComparison.Ordinal)));
        Assert.HasCount(2, opener.Opened);
        Assert.IsTrue(opener.Opened.All(channel => channel.IsDisposed));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenBothAddressesAreSilent_EachTimesOutAndFailedToConnectIsWrittenOnce()
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener();
        var firstExpired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var events = new RecordingTransferEvents
        {
            OnInfo = line =>
            {
                if (line.EndsWith("ERR_HANDSHAKE_TIMEOUT", StringComparison.Ordinal))
                {
                    firstExpired.TrySetResult();
                }
            },
        };
        var connector = Connector(opener, clock, resolver: new FakeDnsResolver(IPAddress.Loopback, SecondAddress));

        // The clock moves only once the dial waits on it, so the two attempts never run at the same time (BL-7392):
        // the second is dialled at 200 ms, the first expires at 10 s and the second 200 ms later.
        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        await opener.WaitingToReceive.WaitAsync();
        clock.Advance(200);
        await opener.WaitingToReceive.WaitAsync();
        clock.Advance(9800);
        await firstExpired.Task;
        clock.Advance(200);
        var result = await connecting;

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(2, events.Info.Count(line => line.EndsWith("ERR_HANDSHAKE_TIMEOUT", StringComparison.Ordinal)));
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheLimitEndsASilentAddressAfterAFailedOne_TheErrorIsTheTimeouts()
    {
        var clock = new ManualTimeProvider();
        var opener = new QuicServerChannelOpener { ServerFor = endPoint => endPoint.Address.Equals(SecondAddress) ? Server(closeAfterClientHello: 0x1) : null };
        var events = new RecordingTransferEvents();
        var connector = Connector(opener, clock, resolver: new FakeDnsResolver(IPAddress.Loopback, SecondAddress), connectTimeout: TimeSpan.FromSeconds(1));

        var connecting = connector.ConnectMultiplexedAsync(Target(events), CancellationToken.None).AsTask();
        var result = await AdvanceUntilDoneAsync(clock, connecting);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.StartsWith("Connection timeout after ", result.ErrorMessage!);
        Assert.DoesNotContain(line => line.EndsWith("ERR_HANDSHAKE_TIMEOUT", StringComparison.Ordinal), events.Info);
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
    }

    // Moves the clock in small steps, so each timer the dial registers on the way fires.
    private static async Task<MultiplexedConnectResult> AdvanceUntilDoneAsync(ManualTimeProvider clock, Task<MultiplexedConnectResult> connecting)
    {
        while (!connecting.IsCompleted)
        {
            clock.Advance(50);
            await Task.Delay(1);
        }

        return await connecting;
    }
}
