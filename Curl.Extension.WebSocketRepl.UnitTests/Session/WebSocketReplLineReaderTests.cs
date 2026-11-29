namespace Curl.Extension.WebSocketRepl.Session;

/// <summary>Pins how the typed lines pass from one caller to the next.</summary>
[TestClass]
public sealed class WebSocketReplLineReaderTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task OfferNextLineAsync_WaitAbandoned_GivesTheSameReadsLineToTheNextCaller()
    {
        PendingLineReader input = new();
        using WebSocketReplLineReader lines = new(input);
        using CancellationTokenSource abandon = new();
        List<string?> offered = [];

        Task abandoned = lines.OfferNextLineAsync(line => Use(offered, line), abandon.Token);
        await input.FirstReadStarted.WaitAsync(TestContext.CancellationToken);
        await abandon.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => abandoned);
        input.TypeFirstLine("kept");
        await lines.OfferNextLineAsync(line => Use(offered, line), TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "kept" }, offered);
        Assert.AreEqual(1, input.Reads);
    }

    [TestMethod]
    public async Task OfferNextLineAsync_LineNotUsed_OffersItAgain()
    {
        using WebSocketReplLineReader lines = new(new ScriptedLineReader(true, "one", "two"));
        List<string?> offered = [];

        await lines.OfferNextLineAsync(
            line =>
            {
                offered.Add(line);
                return Task.FromResult(false);
            },
            TestContext.CancellationToken);
        await lines.OfferNextLineAsync(line => Use(offered, line), TestContext.CancellationToken);
        await lines.OfferNextLineAsync(line => Use(offered, line), TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "one", "one", "two" }, offered);
    }

    [TestMethod]
    public async Task OfferNextLineAsync_TwoCallersAtOnce_GivesTheLineToOnlyOne()
    {
        PendingLineReader input = new();
        using WebSocketReplLineReader lines = new(input);
        using CancellationTokenSource abandon = new();
        List<string?> first = [];
        List<string?> second = [];

        Task firstCall = lines.OfferNextLineAsync(line => Use(first, line), TestContext.CancellationToken);
        Task secondCall = lines.OfferNextLineAsync(line => Use(second, line), abandon.Token);
        input.TypeFirstLine("once");
        await firstCall.WaitAsync(TestContext.CancellationToken);
        await abandon.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => secondCall);

        CollectionAssert.AreEqual(new[] { "once" }, first);
        Assert.IsEmpty(second);
    }

    [TestMethod]
    public async Task OfferNextLineAsync_WithoutACallback_Throws()
    {
        using WebSocketReplLineReader lines = new(TextReader.Null);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => lines.OfferNextLineAsync(null!, TestContext.CancellationToken));
    }

    private static Task<bool> Use(List<string?> offered, string? line)
    {
        offered.Add(line);
        return Task.FromResult(true);
    }
}
