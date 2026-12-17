using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Network;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins what a handle with no tool inputs hands a <c>file</c> handler for <c>CURLOPT_RANGE</c> and
/// <c>CURLOPT_BUFFERSIZE</c> (BL-6768): the range parsed as <c>-r</c> is, its text unchanged, and the buffer size.
/// </summary>
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    public async Task PerformAsync_FileUrlWithARange_GivesTheHandlerTheParsedRangeAndItsText()
    {
        RecordingProtocolHandler handler = RecordingProtocolHandler.WritingPath("file");

        await PerformFileAsync(handler, new EasyTransferOptions { Range = "2-99", BufferSize = 4096 });

        ITransferContext context = handler.Contexts.Single();
        Assert.AreEqual(ByteRange.Bounded(2, 99), context.Range);
        Assert.AreEqual("2-99", context.RangeText);
        Assert.AreEqual(4096L, context.ReceiveBufferSize);
    }

    [TestMethod]
    public async Task PerformAsync_FileUrlWithoutARange_GivesTheHandlerNoRange()
    {
        RecordingProtocolHandler handler = RecordingProtocolHandler.WritingPath("file");

        await PerformFileAsync(handler, new EasyTransferOptions());

        ITransferContext context = handler.Contexts.Single();
        Assert.IsNull(context.Range);
        Assert.IsNull(context.RangeText);
    }

    [TestMethod]
    public async Task PerformAsync_FileUrlWithARangeThatNamesNone_GivesTheHandlerOnlyTheText()
    {
        RecordingProtocolHandler handler = RecordingProtocolHandler.WritingPath("file");

        await PerformFileAsync(handler, new EasyTransferOptions { Range = "abc" });

        ITransferContext context = handler.Contexts.Single();
        Assert.IsNull(context.Range);
        Assert.AreEqual("abc", context.RangeText);
    }

    private static async Task PerformFileAsync(RecordingProtocolHandler handler, EasyTransferOptions transfer)
    {
        await using ManagedEasyTransfer easy = EasyOn(TimeProvider.System, handler);
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "file:///dir/x" }, Transfer = transfer };

        _ = await easy.PerformAsync(CancellationToken.None);
    }
}
