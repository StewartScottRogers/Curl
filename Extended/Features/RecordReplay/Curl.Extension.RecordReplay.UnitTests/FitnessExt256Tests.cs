using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.RecordReplay.UnitTests;

/// <summary>EXT-256 (ADR-1776): a recording answers only the <c>-r</c> or <c>-C</c> range it was made with.</summary>
[TestClass]
public sealed class FitnessExt256Tests
{
    private string _directory = null!;

    [TestInitialize]
    public void CreatePath() => _directory = Path.Combine(Path.GetTempPath(), "recordreplay-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("0-4", null, "0-4", null, CurlExitCode.Ok)]
    [DataRow("0-4", null, "5-9", null, CurlExitCode.CouldntConnect)]
    [DataRow("0-4", null, null, null, CurlExitCode.CouldntConnect)]
    [DataRow(null, null, "0-4", null, CurlExitCode.CouldntConnect)]
    [DataRow(null, 5L, null, 5L, CurlExitCode.Ok)]
    [DataRow(null, 5L, null, 6L, CurlExitCode.CouldntConnect)]
    [DataRow(null, 0L, null, null, CurlExitCode.Ok)]
    public async Task ExecuteAsync_Replay_AnswersOnlyTheRecordedRange(string? recordedRange, long? recordedResume, string? replayedRange, long? replayedResume, CurlExitCode expected)
    {
        await Hook(RecordReplayExtension.RecordOption).ExecuteAsync(Context(recordedRange, recordedResume), _ => ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 206 } }));

        TransferResult result = await Hook(RecordReplayExtension.ReplayOption).ExecuteAsync(Context(replayedRange, replayedResume), _ => throw new AssertFailedException("The server was contacted."));

        Assert.AreEqual(expected, result.ExitCode);
    }

    private ITransferHook Hook(ExtensionOption option) =>
        RecordReplayExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [option.Name] = _directory }))!;

    private static TransferContext Context(string? range, long? resumeFrom) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions(),
        RangeText = range,
        ResumeFrom = resumeFrom,
    };
}
