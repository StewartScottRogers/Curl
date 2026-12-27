using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.RecordReplay.UnitTests;

[TestClass]
public sealed class FitnessExt306And337Tests
{
    private readonly string _directory = Directory.CreateTempSubdirectory("rr-ext306-").FullName;

    [TestCleanup]
    public void DeleteTheDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("HTTP/1.1 206 Partial Content\r\nContent-Range: bytes 0-3/16\r\n\r\n", "abcd")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 16\r\n\r\n", "abcd")]
    public async Task ExecuteAsync_ReplayingPartOfAResponse_FailsAndWritesNothing_Ext306(string head, string body)
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(), Server(head, body));
        var replay = Context();

        var result = await RunAsync(RecordReplayExtension.ReplayOption.Name, replay, _ => throw new AssertFailedException("The server was contacted."));

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(0, replay.Output.Length);
        Assert.AreEqual(0, replay.HeaderOutput!.Length);
    }

    [TestMethod]
    [DataRow("HEAD", 200)]
    [DataRow("GET", 101)]
    [DataRow("GET", 204)]
    [DataRow("GET", 304)]
    public async Task ExecuteAsync_ReplayingAResponseWithNoBodyThatNamesALength_IsNotPartOfOne_Ext306(string method, int status)
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(method: method), Server($"HTTP/1.1 {status} X\r\nContent-Length: 16\r\n\r\n", string.Empty));

        var result = await RunAsync(RecordReplayExtension.ReplayOption.Name, Context(method: method), _ => throw new AssertFailedException("The server was contacted."));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public void RangeOf_ATransferThatIsNotHttp_IsNone_Ext306() =>
        Assert.IsNull(ExchangeKey.RangeOf(new TransferContext { Url = CurlUrl.Parse("ftp://example.com/r"), Output = Stream.Null }));

    [TestMethod]
    public async Task ExecuteAsync_ARangeHeader_IsRecordedApartFromTheWholeResource_Ext306()
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context("Range: bytes=0-3"), Server("HTTP/1.1 206 Partial Content\r\n\r\n", "abcd"));

        var whole = await RunAsync(RecordReplayExtension.ReplayOption.Name, Context(), _ => throw new AssertFailedException("The server was contacted."));
        var part = await RunAsync(RecordReplayExtension.ReplayOption.Name, Context("Range: bytes=0-3"), _ => throw new AssertFailedException("The server was contacted."));

        Assert.AreEqual(CurlExitCode.CouldntConnect, whole.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, part.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RecordingCompressed_KeepsTheBodyAsSentAndPassesItToTheTap_Ext337()
    {
        using var tap = new MemoryStream();
        var context = Context(compressed: true, tap: tap);

        await RunAsync(RecordReplayExtension.RecordOption.Name, context, async inner =>
        {
            await inner.Http!.ContentCodedBodyTap!.WriteAsync("coded"u8.ToArray());
            return await Server("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 5\r\n\r\n", "decoded body")(inner);
        });

        var written = Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(_directory).Single()));
        Assert.EndsWith("coded", written);
        Assert.Contains("Content-Encoding: gzip", written);
        Assert.AreEqual("coded", Encoding.Latin1.GetString(tap.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_RecordingADecodedBodyWithNoCodedBytes_DropsTheCodingFields_Ext337()
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(compressed: true), Server("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 5\r\nX-Kept: 1\r\n\r\n", "decoded body"));

        var written = Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(_directory).Single()));
        Assert.DoesNotContain("Content-Encoding", written);
        Assert.DoesNotContain("Content-Length", written);
        Assert.Contains("X-Kept: 1\r\n", written);
    }

    [TestMethod]
    [DataRow(true, "DECODED", 7)]
    [DataRow(false, "coded", null)]
    public async Task ExecuteAsync_Replaying_DecodesOnlyUnderCompressed_Ext337(bool compressed, string expected, int? delivered)
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(), Server("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: 5\r\n\r\n", "coded"));
        var replay = Context(compressed: compressed);

        var result = await RunAsync(RecordReplayExtension.ReplayOption.Name, replay, _ => throw new AssertFailedException("The server was contacted."), Decoding(TransferResult.Success(7)));

        Assert.AreEqual(expected, Encoding.Latin1.GetString(((MemoryStream)replay.Output).ToArray()));
        Assert.AreEqual(5, result.Report!.DownloadSize);
        Assert.AreEqual((long?)delivered, result.Report!.DeliveredSize);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow(0L, null)]
    [DataRow(1000L, 1000L)]
    public async Task ExecuteAsync_ReplayingCompressed_LimitsTheDecodedBytesByMaxFileSize_Ext337(long? maxFileSize, long? limit)
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(), Server("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\n\r\n", "coded"));
        long? given = -1;
        var replay = Context(compressed: true);
        var limited = new TransferContext { Url = replay.Url, Output = replay.Output, Http = replay.Http, MaxFileSize = maxFileSize };

        await RunAsync(
            RecordReplayExtension.ReplayOption.Name,
            limited,
            _ => throw new AssertFailedException("The server was contacted."),
            (_, _, _, maximum, _) =>
            {
                given = maximum;
                return Task.FromResult(TransferResult.Success(0));
            });

        Assert.AreEqual(limit, given);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplayingABodyThatDoesNotDecode_FailsAsTheDecodingSays_Ext337()
    {
        await RunAsync(RecordReplayExtension.RecordOption.Name, Context(), Server("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\n\r\n", "coded"));

        var result = await RunAsync(RecordReplayExtension.ReplayOption.Name, Context(compressed: true), _ => throw new AssertFailedException("The server was contacted."), Decoding(TransferResult.Failure(CurlExitCode.BadContentEncoding, "bad")));

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_TwoTransfersRecordingOneUrlAtOnce_BothSucceedAndLeaveNoTemporaryFile_Ext306()
    {
        for (var round = 0; round < 20; round++)
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
                await RunAsync(RecordReplayExtension.RecordOption.Name, Context(), Server("HTTP/1.1 200 OK\r\n\r\n", new string('a', 4096))))));

            Assert.IsTrue(results.All(result => result.IsSuccess));
        }

        Assert.HasCount(1, Directory.GetFiles(_directory));
    }

    private static RecordedContentDecoding Decoding(TransferResult result) => async (_, _, output, _, cancellationToken) =>
    {
        await output.WriteAsync("DECODED"u8.ToArray(), cancellationToken);
        return result;
    };

    private ValueTask<TransferResult> RunAsync(string option, ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next, RecordedContentDecoding? decoding = null)
    {
        var hook = RecordReplayExtension.HookFor(new(new Dictionary<string, string> { [option] = _directory }))!;
        return hook.ExecuteAsync(context, new TransferHookServices(new Unused(), new Unused()) { ContentDecoding = decoding }, next);
    }

    private static TransferContext Context(string? header = null, bool compressed = false, Stream? tap = null, string? method = null) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions { Headers = header is null ? [] : [header], Compressed = compressed, ContentCodedBodyTap = tap, CustomMethod = method },
    };

    private static Func<ITransferContext, ValueTask<TransferResult>> Server(string head, string body) => async context =>
    {
        await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes(head));
        await context.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
        var code = int.Parse(head.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
        return TransferResult.Success(body.Length) with { Report = new TransferReport { ResponseCode = code } };
    };

    private sealed class Unused : IConnector, IConnectionListener
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The connector was used.");

        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The listener was used.");
    }
}
