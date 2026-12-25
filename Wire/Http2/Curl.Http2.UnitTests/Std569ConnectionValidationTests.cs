using static Curl.Http2.Http2Test;

namespace Curl.Http2;

/// <summary>
/// Pins STD-569: the frames curl 8.24.0's nghttp2 refuses or takes, measured with
/// <c>Record-CurlExchange.ps1</c> (BL-7048).
/// </summary>
[TestClass]
public sealed class Std569ConnectionValidationTests
{
    private static readonly byte[] StatusOk = [0x88];

    [TestMethod]
    public async Task ReadStreamFrameAsync_GoAwayRaisingTheLastStream_IsAProtocolError()
    {
        var connection = await ConnectAsync(Wire(GoAway(1), GoAway(3)));

        await AssertProtocolErrorAsync(connection);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_GoAwayLoweringTheLastStream_IsTaken()
    {
        var connection = await ConnectAsync(Wire(GoAway(3), GoAway(1), Head()));

        Assert.AreEqual(1, (await connection.ReadStreamFrameAsync(CancellationToken.None))!.StreamId);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_ASecondSettingsAcknowledgement_IsAProtocolError()
    {
        var connection = await ConnectAsync(Wire(Http2FrameFactory.CreateSettingsAcknowledgement(), Http2FrameFactory.CreateSettingsAcknowledgement()));

        await AssertProtocolErrorAsync(connection);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_ASecondAcknowledgementOfASettingsTheCallerSent_IsTaken()
    {
        var connection = await ConnectAsync(Wire(Http2FrameFactory.CreateSettingsAcknowledgement(), Http2FrameFactory.CreateSettingsAcknowledgement(), Head()));

        connection.ExpectSettingsAcknowledgement();

        Assert.AreEqual(1, (await connection.ReadStreamFrameAsync(CancellationToken.None))!.StreamId);
    }

    [TestMethod]
    [DataRow(new[] { 2u })]
    [DataRow(new[] { 1u, 0u })]
    public async Task ReadStreamFrameAsync_AnEnableConnectProtocolThatIsNotAllowed_IsAProtocolError(uint[] values)
    {
        var connection = await ConnectAsync(Wire([.. values.Select(EnableConnectProtocol)]));

        await AssertProtocolErrorAsync(connection);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_EnableConnectProtocolTurnedOnAndKeptOn_IsTaken()
    {
        var connection = await ConnectAsync(Wire(EnableConnectProtocol(0), EnableConnectProtocol(1), EnableConnectProtocol(1), Head()));

        Assert.AreEqual(1, (await connection.ReadStreamFrameAsync(CancellationToken.None))!.StreamId);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_APriorityFrameDependingOnItself_IsIgnored()
    {
        var priority = new Http2Frame(Http2FrameType.Priority, 0, 1, new byte[] { 0, 0, 0, 1, 16 });
        var connection = await ConnectAsync(Wire(priority, Head()));

        Assert.AreEqual(1, (await connection.ReadStreamFrameAsync(CancellationToken.None))!.StreamId);
    }

    [TestMethod]
    [DataRow("000006000000000001616263", "abc")]
    [DataRow("000008000800000001046162", "ab")]
    [DataRow("000008000800000001046162630000", "abc")]
    public async Task ReadStreamFrameAsync_ADataFrameCutOff_HandsOnTheBytesThatArrived(string cut, string expected)
    {
        var connection = await ConnectAsync([.. Wire(Head()), .. Convert.FromHexString(cut)]);
        connection.ReturnsDataOfACutFrame = true;
        _ = await connection.ReadStreamFrameAsync(CancellationToken.None);

        var data = await connection.ReadStreamFrameAsync(CancellationToken.None);

        Assert.AreEqual(expected, System.Text.Encoding.ASCII.GetString(data!.Content.Span));
        Assert.IsFalse(data.IsEndStream);
        Assert.IsNull(await connection.ReadStreamFrameAsync(CancellationToken.None));
        Assert.IsTrue(connection.IsClosedByPeer);
    }

    [TestMethod]
    [DataRow("000006000100000001")]
    [DataRow("00000600080000000104")]
    [DataRow("000006000000000009616263")]
    [DataRow("000008060000000000616263")]
    public async Task ReadStreamFrameAsync_ACutFrameWithNoDataToHandOn_ThrowsTheCutFrame(string cut)
    {
        var connection = await ConnectAsync([.. Wire(Head()), .. Convert.FromHexString(cut)]);
        connection.ReturnsDataOfACutFrame = true;
        _ = await connection.ReadStreamFrameAsync(CancellationToken.None);

        var failure = await Assert.ThrowsExactlyAsync<Http2TruncatedFrameException>(() => connection.ReadStreamFrameAsync(CancellationToken.None));

        Assert.IsLessThan(failure.DeclaredLength, failure.Frame.Payload.Length);
    }

    [TestMethod]
    public async Task ReadStreamFrameAsync_ADataFrameCutOffWhereCutDataIsNotAskedFor_ThrowsTheCutFrame()
    {
        var connection = await ConnectAsync([.. Wire(Head()), .. Convert.FromHexString("000006000000000001616263")]);
        _ = await connection.ReadStreamFrameAsync(CancellationToken.None);

        _ = await Assert.ThrowsExactlyAsync<Http2TruncatedFrameException>(() => connection.ReadStreamFrameAsync(CancellationToken.None));
    }

    private static Http2Frame GoAway(int lastStreamId) => Http2FrameFactory.CreateGoAway(lastStreamId, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty);

    private static Http2Frame EnableConnectProtocol(uint value) => Http2FrameFactory.CreateSettings([new Http2Setting((Http2SettingIdentifier)8, value)]);

    private static Http2Frame Head() => Http2FrameFactory.CreateHeaders(1, StatusOk, isEndStream: false, isEndHeaders: true);

    private static async Task<Http2Connection> ConnectAsync(byte[] fromPeer)
    {
        var connection = new Http2Connection(new PeerStream(fromPeer));
        await connection.WriteHeadersAsync(connection.OpenStream(), new byte[] { 0x82 }, isEndStream: true, CancellationToken.None);
        return connection;
    }

    private static async Task AssertProtocolErrorAsync(Http2Connection connection)
    {
        var failure = await Assert.ThrowsExactlyAsync<Http2ProtocolException>(async () =>
        {
            while (await connection.ReadStreamFrameAsync(CancellationToken.None) is not null)
            {
            }
        });
        Assert.AreEqual(Http2ErrorCode.ProtocolError, failure.ErrorCode);
    }
}
