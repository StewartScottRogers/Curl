using System.Text;

using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-7072: a tunnel through an HTTP/2 proxy that is read and written at the same time, as an upload is. The proxy is played
/// step by step, and every call runs as far as it can before it returns, so a test knows what is waiting without a clock.
/// The failure texts are curl 8.24.0's (measured, BL-7072 Notes).
/// </summary>
[TestClass]
public sealed class Http2ProxyTunnelDuplexTests
{
    private const string ResetText = "HTTP/2 stream 1 reset by server (error 0x8 CANCEL)";

    // Only ends a test that would otherwise hang.
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(60);

    private static readonly byte[] MoreThanTheWindow = [.. Enumerable.Range(0, Http2Settings.DefaultInitialWindowSize + 1000).Select(index => (byte)index)];

    [TestMethod]
    [DataRow(0, 1, DisplayName = "connection window first")]
    [DataRow(1, 0, DisplayName = "stream window first")]
    public async Task WriteAsync_PastTheWindowUnderAPendingRead_WaitsForBothWindowsAndArrivesWhole(int firstWindow, int secondWindow)
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();
        Assert.IsFalse(write.IsCompleted);

        proxy.Send(Http2FrameFactory.CreateWindowUpdate(firstWindow, 5000), Data("abc"));

        // The DATA came after the first window, so that one has been counted, and the write still lacks the other.
        Assert.AreEqual("abc", await read.WaitAsync(HangGuard));
        Assert.AreEqual(Http2Settings.DefaultInitialWindowSize, (await DataSentAsync(proxy)).Length);
        Assert.IsFalse(write.IsCompleted);

        proxy.Send(Http2FrameFactory.CreateWindowUpdate(secondWindow, 5000));
        await write.WaitAsync(HangGuard);
        CollectionAssert.AreEqual(MoreThanTheWindow, await DataSentAsync(proxy));
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheProxyRaisesTheInitialWindowMeanwhile_UsesIt()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        proxy.Send(
            Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.InitialWindowSize, Http2Settings.DefaultInitialWindowSize + 1000)]),
            Http2FrameFactory.CreateWindowUpdate(0, 1000));

        await write.WaitAsync(HangGuard);
        CollectionAssert.AreEqual(MoreThanTheWindow, await DataSentAsync(proxy));
    }

    [TestMethod]
    public async Task WriteAsync_WhenCancelledWhileItWaitsForWindow_StopsAndLeavesThePendingReadRunning()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        using var cancellation = new CancellationTokenSource();
        var write = tunnel.WriteAsync(MoreThanTheWindow, cancellation.Token).AsTask();

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => write.WaitAsync(HangGuard));
        Assert.IsFalse(read.IsCompleted);
        proxy.Send(Data("abc"));
        Assert.AreEqual("abc", await read.WaitAsync(HangGuard));
    }

    [TestMethod]
    public async Task ReadAsync_WhenCancelledPartWayThroughAFrame_LosesNoneOfItForTheNextRead()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        using var cancellation = new CancellationTokenSource();
        var cancelled = tunnel.ReadAsync(new byte[8], cancellation.Token).AsTask();
        var frame = Http2FrameCodec.Serialize(Data("abc")).ToArray();
        proxy.SendBytes(frame.AsMemory(0, 4));

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled.WaitAsync(HangGuard));
        proxy.SendBytes(frame.AsMemory(4));
        Assert.AreEqual("abc", await ReadTextAsync(tunnel).WaitAsync(HangGuard));
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheTargetEndsItsSideMeanwhile_GoesOnWaitingAndSendsTheRest()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        proxy.Send(Http2FrameFactory.CreateData(1, default, isEndStream: true));

        Assert.AreEqual("", await read.WaitAsync(HangGuard));
        Assert.IsFalse(write.IsCompleted);
        proxy.Send(Http2FrameFactory.CreateWindowUpdate(0, 1000), Http2FrameFactory.CreateWindowUpdate(1, 1000));
        await write.WaitAsync(HangGuard);
        CollectionAssert.AreEqual(MoreThanTheWindow, await DataSentAsync(proxy));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "before the target's end")]
    [DataRow(true, DisplayName = "after the target's end")]
    public async Task WriteAsync_WhenTheProxyDeclinesTheRestWithNoErrorMeanwhile_DropsItAndTheReadEnds(bool afterEndStream)
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        if (afterEndStream)
        {
            proxy.Send(Http2FrameFactory.CreateData(1, default, isEndStream: true));
        }

        proxy.Send(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.NoError));

        await write.WaitAsync(HangGuard);
        Assert.AreEqual("", await read.WaitAsync(HangGuard));
        Assert.AreEqual(Http2Settings.DefaultInitialWindowSize, (await DataSentAsync(proxy)).Length);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheProxyResetsTheTunnelMeanwhile_FailsAndSoDoesThePendingRead()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        proxy.Send(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel));

        Assert.AreEqual(ResetText, await TunnelEndAsync(write));
        Assert.AreEqual(ResetText, await TunnelEndAsync(read));
    }

    [TestMethod]
    public async Task WriteAsync_WhenAGoAwayRefusesTheTunnelMeanwhile_FailsAndSoDoesThePendingRead()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        proxy.Send(Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.NoError, default));

        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x7 REFUSED_STREAM)", await TunnelEndAsync(write));
        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x7 REFUSED_STREAM)", await TunnelEndAsync(read));
    }

    [TestMethod]
    public async Task WriteAsync_WhenAGoAwayThatCoversTheTunnelComesMeanwhile_GoesOnWaitingAndSendsTheRest()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();

        proxy.Send(
            Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.NoError, default),
            Http2FrameFactory.CreateWindowUpdate(0, 1000),
            Http2FrameFactory.CreateWindowUpdate(1, 1000));

        await write.WaitAsync(HangGuard);
        CollectionAssert.AreEqual(MoreThanTheWindow, await DataSentAsync(proxy));
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheProxysConnectionBreaksMeanwhile_FailsAsAReceiveAndEveryReadWithTheBreak()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        var write = tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None).AsTask();
        var broken = new MissingCloseNotifyException("Unexpected TLS EOF (missing close_notify)");

        proxy.End(broken);

        Assert.AreEqual(broken.Message, await TunnelEndAsync(write));
        Assert.AreSame(broken, await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(() => read.WaitAsync(HangGuard)));
        Assert.AreSame(broken, await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(() => ReadTextAsync(tunnel)));
    }

    [TestMethod]
    public async Task ReadAsync_WhileTheProxyReadsNothing_StillGetsWhatTheProxySends()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        proxy.HoldWrites();
        var write = tunnel.WriteAsync("upload"u8.ToArray(), CancellationToken.None).AsTask();

        // The PING's answer has to wait behind the upload's DATA; the read must not wait for either.
        proxy.Send(Http2FrameFactory.CreatePing(7, isAcknowledgement: false), Data("abc"));

        Assert.AreEqual("abc", await ReadTextAsync(tunnel).WaitAsync(HangGuard));
        Assert.IsFalse(write.IsCompleted);
        proxy.ReleaseWrites();
        await write.WaitAsync(HangGuard);
        await tunnel.FlushAsync(CancellationToken.None).AsTask().WaitAsync(HangGuard);
        CollectionAssert.AreEqual(
            new[] { Http2FrameType.Data, Http2FrameType.Ping },
            (await proxy.WrittenFramesAsync()).TakeLast(2).Select(frame => frame.Type).ToArray());
    }

    [TestMethod]
    public async Task WriteAsync_WhenItsDataIsCreditedBeforeItHasGoneOut_DoesNotOverrunTheLargestWindow()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        const int toTheLargest = int.MaxValue - Http2Settings.DefaultInitialWindowSize;
        proxy.Send(Http2FrameFactory.CreateWindowUpdate(0, toTheLargest), Http2FrameFactory.CreateWindowUpdate(1, toTheLargest), Data("a"));
        Assert.AreEqual("a", await ReadTextAsync(tunnel).WaitAsync(HangGuard));
        proxy.HoldWrites();
        var write = tunnel.WriteAsync("upload"u8.ToArray(), CancellationToken.None).AsTask();

        proxy.Send(Http2FrameFactory.CreateWindowUpdate(0, 6), Http2FrameFactory.CreateWindowUpdate(1, 6), Data("b"));

        Assert.AreEqual("b", await ReadTextAsync(tunnel).WaitAsync(HangGuard));
        proxy.ReleaseWrites();
        await write.WaitAsync(HangGuard);
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheProxyAsksForAcknowledgementsItNeverReads_FailsTheTunnel()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        proxy.HoldWrites();
        for (var ping = 0; ping <= Http2Connection.MaximumAcknowledgementsOwed; ping++)
        {
            // The WINDOW_UPDATE between them keeps the PINGs from being a run, which Http2Connection refuses by itself.
            proxy.Send(Http2FrameFactory.CreatePing((ulong)ping, isAcknowledgement: false), Http2FrameFactory.CreateWindowUpdate(0, 1));
        }

        Assert.IsNull(await TunnelEndAsync(ReadTextAsync(tunnel)));
    }

    [TestMethod]
    public async Task ReadAsync_OfAFrameLongerThanAllowed_FailsTheTunnelOnItsHeader()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();

        // A DATA frame header of 16385 bytes, whose payload never comes.
        proxy.SendBytes(new byte[] { 0, 0x40, 1, 0, 0, 0, 0, 0, 1 });

        Assert.IsNull(await TunnelEndAsync(ReadTextAsync(tunnel)));
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheProxysConnectionRefusesTheBytes_FailsWithThatAndSoDoesTheFlush()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        proxy.ExceptionOnWrite = new IOException("broken");

        Assert.AreSame(proxy.ExceptionOnWrite, await Assert.ThrowsExactlyAsync<IOException>(async () => await tunnel.WriteAsync(new byte[1], CancellationToken.None)));
        Assert.AreSame(proxy.ExceptionOnWrite, await Assert.ThrowsExactlyAsync<IOException>(async () => await tunnel.FlushAsync(CancellationToken.None)));
    }

    [TestMethod]
    public async Task DisposeAsync_UnderAPendingReadAndWrite_EndsBothBeforeTheConnectionGoes()
    {
        var (proxy, tunnel) = await OpenTunnelAsync();
        var read = ReadTextAsync(tunnel);
        proxy.HoldWrites();
        var write = tunnel.WriteAsync("upload"u8.ToArray(), CancellationToken.None).AsTask();

        await tunnel.DisposeAsync().AsTask().WaitAsync(HangGuard);

        Assert.IsTrue(proxy.IsDisposedWhileIdle);
        await Assert.ThrowsAsync<OperationCanceledException>(() => read.WaitAsync(HangGuard));
        await Assert.ThrowsAsync<OperationCanceledException>(() => write.WaitAsync(HangGuard));
    }

    [TestMethod]
    public async Task OpenAsync_WhileItsAcknowledgementIsStillGoingOut_DoesNotOpenYet()
    {
        var proxy = new LiveProxyConnection();
        var headerFields = Http2ProxyTunnelConnection.ConnectHeaderFields("upload.test:443", null, null);
        using var connect = new CancellationTokenSource();
        var opening = Http2ProxyTunnelConnection.OpenAsync(proxy, headerFields, connect.Token).AsTask();
        proxy.HoldWrites();

        proxy.SendBytes(TcpConnectorTests.ProxyFrames(TcpConnectorTests.StatusHeaders(1, "200")));

        Assert.IsFalse(opening.IsCompleted);
        proxy.ReleaseWrites();
        var (_, tunnel) = await opening.WaitAsync(HangGuard);
        await connect.CancelAsync();
        await tunnel!.WriteAsync("upload"u8.ToArray(), CancellationToken.None).AsTask().WaitAsync(HangGuard);
        CollectionAssert.AreEqual("upload"u8.ToArray(), await DataSentAsync(proxy));
    }

    [TestMethod]
    public void TheFrameConnection_TakesItsSecurityAndRemoteEndFromTheProxysConnection()
    {
        var proxy = new LiveProxyConnection();

        var frames = new Http2TunnelFrameConnection(proxy);

        Assert.IsTrue(frames.IsSecure);
        Assert.AreSame(proxy.RemoteEndPoint, frames.RemoteEndPoint);
    }

    private static Http2Frame Data(string text) => Http2FrameFactory.CreateData(1, Encoding.ASCII.GetBytes(text), isEndStream: false);

    private static async Task<(LiveProxyConnection Proxy, Http2ProxyTunnelConnection Tunnel)> OpenTunnelAsync()
    {
        var proxy = new LiveProxyConnection();
        proxy.SendBytes(TcpConnectorTests.ProxyFrames(TcpConnectorTests.StatusHeaders(1, "200")));
        var headerFields = Http2ProxyTunnelConnection.ConnectHeaderFields("upload.test:443", null, null);
        var (_, tunnel) = await Http2ProxyTunnelConnection.OpenAsync(proxy, headerFields, CancellationToken.None).AsTask().WaitAsync(HangGuard);
        return (proxy, tunnel!);
    }

    private static async Task<string> ReadTextAsync(Http2ProxyTunnelConnection tunnel)
    {
        var buffer = new byte[8];
        var read = await tunnel.ReadAsync(buffer, CancellationToken.None);
        return Encoding.ASCII.GetString(buffer, 0, read);
    }

    private static async Task<string?> TunnelEndAsync(Task use) =>
        (await Assert.ThrowsExactlyAsync<HttpProxyTunnelEndedException>(() => use.WaitAsync(HangGuard))).CurlMessage;

    private static async Task<byte[]> DataSentAsync(LiveProxyConnection proxy) =>
        [.. (await proxy.WrittenFramesAsync()).Where(frame => frame.Type == Http2FrameType.Data).SelectMany(frame => frame.Payload.ToArray())];
}
