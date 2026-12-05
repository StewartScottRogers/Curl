using System.Text;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.RecordReplay.UnitTests;

/// <summary>
/// Pins that <c>--replay</c> and <c>--record</c> write a response's head once under <c>-D</c> (EXT-137): the
/// transfer's header output already is the <c>-D</c> stream, so the head must not also go to the dump output.
/// </summary>
[TestClass]
public sealed class RecordReplayDumpHeaderTests
{
    private const string Head = "HTTP/1.1 200 OK\r\nX-A: 1\r\n\r\n";

    private string _directory = null!;

    [TestInitialize]
    public void CreatePath() => _directory = Path.Combine(Path.GetTempPath(), "recordreplay-dump-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplayUnderDumpHeaderAlone_WritesTheHeadOnce_Ext137()
    {
        await RecordAsync(new MemoryStream());
        var dump = new MemoryStream();

        await Hook(replay: _directory).ExecuteAsync(Context(dump), NeverCalled);

        Assert.AreEqual(Head, Text(dump));
    }

    [TestMethod]
    public async Task ExecuteAsync_RecordUnderDumpHeaderAlone_WritesTheHeadOnce_Ext137()
    {
        var dump = new MemoryStream();

        await RecordAsync(dump);

        Assert.AreEqual(Head, Text(dump));
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplayOfAFailureUnderFailAndDumpHeader_WritesTheHeadToTheDumpOnce_Ext137()
    {
        await RecordAsync(new MemoryStream(), "HTTP/1.1 404 Not Found\r\n\r\n", 404);
        var dump = new MemoryStream();
        var failing = new TransferContext
        {
            Url = CurlUrl.Parse("http://example.com/r"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            DumpHeaderOutput = dump,
            Http = new HttpRequestOptions { Fail = HttpFailMode.Fail },
        };

        await Hook(replay: _directory).ExecuteAsync(failing, NeverCalled);

        Assert.AreEqual("HTTP/1.1 404 Not Found\r\n\r\n", Text(dump));
        Assert.AreEqual(string.Empty, Text(failing.HeaderOutput!));
    }

    private async Task RecordAsync(MemoryStream dump, string head = Head, int code = 200) =>
        await Hook(record: _directory).ExecuteAsync(Context(dump), async context =>
        {
            await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes(head));
            await context.Output.WriteAsync("ok"u8.ToArray());
            return TransferResult.Success(2) with { Report = new TransferReport { ResponseCode = code } };
        });

    private static ValueTask<TransferResult> NeverCalled(ITransferContext context) => throw new AssertFailedException("The server was contacted.");

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    private static ITransferHook Hook(string? replay = null, string? record = null)
    {
        var values = new Dictionary<string, string>();
        if (replay is not null)
        {
            values[RecordReplayExtension.ReplayOption.Name] = replay;
        }

        if (record is not null)
        {
            values[RecordReplayExtension.RecordOption.Name] = record;
        }

        return RecordReplayExtension.HookFor(new(values))!;
    }

    /// <summary>A context as <c>-D file</c> alone makes it: the header output and the dump output are the one stream.</summary>
    private static TransferContext Context(MemoryStream dump) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        HeaderOutput = dump,
        DumpHeaderOutput = dump,
        Http = new HttpRequestOptions(),
    };
}
