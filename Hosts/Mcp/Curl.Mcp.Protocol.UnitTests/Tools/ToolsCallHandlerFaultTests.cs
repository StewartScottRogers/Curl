using System.Text.Json;
using Curl.Mcp.Protocol.Model;

namespace Curl.Mcp.Protocol.Tools;

[TestClass]
public sealed class ToolsCallHandlerFaultTests
{
    private const string AbandonedText = "The tool 'slow' did not finish within 7 seconds and was abandoned; it may still be running.";

    private static readonly JsonElement Call = JsonDocument.Parse("""{"name":"slow"}""").RootElement.Clone();

    private static ToolsCallHandler Handler(IMcpTool tool, IMcpToolCallGuard guard, TimeProvider? clock = null, Action<string>? log = null)
    {
        McpServerRegistry registry = new();
        registry.Add(tool);
        return new ToolsCallHandler(registry, log ?? (_ => { }), TimeSpan.FromSeconds(7), clock, guard);
    }

    private static string TextOf(JsonElement result) => result.GetProperty("content")[0].GetProperty("text").GetString()!;

    [TestMethod]
    public async Task HandleAsync_ToolNeverFinishes_IsCancelledAbandonedCountedAndAnsweredWithAToolError()
    {
        FiringTimeProvider clock = new();
        RecordingToolCallGuard guard = new();
        HangingMcpTool tool = new();
        List<string> logged = [];

        Task<JsonElement> answering = Handler(tool, guard, clock, logged.Add).HandleAsync(Call, CancellationToken.None).AsTask();
        await clock.FireAsync();
        JsonElement result = await answering.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(TimeSpan.FromSeconds(7), clock.DueTime);
        Assert.IsTrue(result.GetProperty("isError").GetBoolean());
        Assert.AreEqual(AbandonedText, TextOf(result));
        Assert.AreEqual(1, guard.Failures);
        CollectionAssert.AreEqual(new[] { AbandonedText }, logged);
        Assert.IsTrue((await tool.Started).IsCancellationRequested);
    }

    [TestMethod]
    public async Task HandleAsync_ToolBlocksBeforeReturningItsTask_IsStillAbandonedAtTheTimeLimit()
    {
        FiringTimeProvider clock = new();
        using ManualResetEventSlim release = new();
        FakeMcpTool tool = new("slow", (_, _) =>
        {
            release.Wait(TimeSpan.FromSeconds(60));
            return McpToolCallResult.Success("late");
        });

        Task<JsonElement> answering = Handler(tool, new RecordingToolCallGuard(), clock).HandleAsync(Call, CancellationToken.None).AsTask();
        await clock.FireAsync();
        JsonElement result = await answering.WaitAsync(TimeSpan.FromSeconds(30));
        release.Set();

        Assert.AreEqual(AbandonedText, TextOf(result));
    }

    [TestMethod]
    public async Task HandleAsync_CancelledRequestWhoseToolNeverFinishes_ThrowsTheCancellationAtTheTimeLimit()
    {
        FiringTimeProvider clock = new();
        using CancellationTokenSource request = new();
        HangingMcpTool tool = new();

        Task<JsonElement> answering = Handler(tool, new RecordingToolCallGuard(), clock).HandleAsync(Call, request.Token).AsTask();
        await tool.Started;
        await request.CancelAsync();
        await clock.FireAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => answering.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [TestMethod]
    public async Task HandleAsync_ToolThrowsATimeoutOfItsOwn_IsAnsweredAsACrash()
    {
        RecordingToolCallGuard guard = new();
        FakeMcpTool tool = new("slow", (_, _) => throw new TimeoutException("inside"));

        JsonElement result = await Handler(tool, guard).HandleAsync(Call, CancellationToken.None);

        Assert.AreEqual("An error occurred invoking 'slow'.", TextOf(result));
        Assert.AreEqual(1, guard.Failures);
    }

    [TestMethod]
    public async Task HandleAsync_ToolsOffLine_AnswersTheGuardsTextWithoutRunningTheTool()
    {
        FakeMcpTool tool = FakeMcpTool.Succeeding("slow");

        JsonElement result = await Handler(tool, new RecordingToolCallGuard("off line: why")).HandleAsync(Call, CancellationToken.None);

        Assert.IsTrue(result.GetProperty("isError").GetBoolean());
        Assert.AreEqual("off line: why", TextOf(result));
        Assert.IsNull(tool.LastArguments);
    }

    [TestMethod]
    public void IdentifyClient_PassesItToTheGuardAndDoesNothingWithoutOne()
    {
        RecordingToolCallGuard guard = new();

        Handler(FakeMcpTool.Succeeding("slow"), guard).IdentifyClient("host 1.0");
        new ToolsCallHandler(new McpServerRegistry(), _ => { }).IdentifyClient("host 1.0");

        Assert.AreEqual("host 1.0", guard.Client);
    }

    private sealed class HangingMcpTool : IMcpTool
    {
        private readonly TaskCompletionSource<CancellationToken> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<CancellationToken> Started => _started.Task;

        public string Name => "slow";

        public string Description => "Never finishes.";

        public string InputSchemaJson => """{"type":"object"}""";

        public McpToolAnnotations? Annotations => null;

        public ValueTask<McpToolCallResult> CallAsync(JsonElement arguments, CancellationToken cancellationToken)
        {
            _started.TrySetResult(cancellationToken);
            return new ValueTask<McpToolCallResult>(new TaskCompletionSource<McpToolCallResult>().Task);
        }
    }
}
