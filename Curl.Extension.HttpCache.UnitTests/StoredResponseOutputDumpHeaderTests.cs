using System.Text;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Pins that a response answered from the cache (a fresh hit, or a 304 revalidation) writes its head once under
/// <c>-D</c> (EXT-137): the transfer's header output already is the <c>-D</c> stream, or a tee of it and
/// <c>-i</c>'s, so the head must not also go to the dump output.
/// </summary>
[TestClass]
public sealed class StoredResponseOutputDumpHeaderTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    private const string Head = "HTTP/1.1 200 OK\r\nETag: \"e1\"\r\nCache-Control: max-age=60\r\n\r\n";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-dump-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AFreshHitUnderDumpHeaderAlone_WritesTheHeadOnce_Ext137()
    {
        await StoreAsync();
        var dump = new MemoryStream();

        await Hook().ExecuteAsync(Context(dump, Noon.AddSeconds(30)), NeverCalled);

        Assert.AreEqual(1, HeadCount(dump));
    }

    [TestMethod]
    public async Task ExecuteAsync_ARevalidated304UnderDumpHeaderAlone_WritesTheHeadOnce_Ext137()
    {
        await StoreAsync();
        var dump = new MemoryStream();

        await Hook().ExecuteAsync(Context(dump, Noon.AddMinutes(5)), NotModified);

        Assert.AreEqual(1, HeadCount(dump));
    }

    [TestMethod]
    public async Task ExecuteAsync_AFreshHitUnderDumpHeaderAndInclude_GivesTheBodyOutputAndTheDumpOneHeadEach_Ext137()
    {
        await StoreAsync();
        var dump = new MemoryStream();
        var body = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://example.com/r"),
            Output = body,
            HeaderOutput = new TeeOfBoth(dump, body),
            DumpHeaderOutput = dump,
            Http = new HttpRequestOptions(),
            TimeProvider = new FixedTimeProvider(Noon.AddSeconds(30)),
        };

        await Hook().ExecuteAsync(context, NeverCalled);

        Assert.AreEqual(1, HeadCount(dump));
        Assert.AreEqual(1, HeadCount(body));
    }

    private async Task StoreAsync()
    {
        var dump = new MemoryStream();
        await Hook().ExecuteAsync(Context(dump, Noon), async context =>
        {
            await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes(Head));
            await context.Output.WriteAsync("ok"u8.ToArray());
            return TransferResult.Success(2) with
            {
                Report = new TransferReport
                {
                    ResponseCode = 200,
                    ResponseHeaders = [new("ETag", "\"e1\""), new("Cache-Control", "max-age=60")],
                },
            };
        });
        Assert.AreEqual(1, HeadCount(dump));
    }

    private static ValueTask<TransferResult> NotModified(ITransferContext context)
    {
        var head = Encoding.Latin1.GetBytes("HTTP/1.1 304 Not Modified\r\nETag: \"e1\"\r\n\r\n");
        return Write(context, head);

        static async ValueTask<TransferResult> Write(ITransferContext context, byte[] head)
        {
            await context.HeaderOutput!.WriteAsync(head);
            return TransferResult.Success(0) with
            {
                Report = new TransferReport { ResponseCode = 304, ResponseHeaders = [new("ETag", "\"e1\"")] },
            };
        }
    }

    private static ValueTask<TransferResult> NeverCalled(ITransferContext context) => throw new AssertFailedException("The origin was contacted.");

    private static int HeadCount(MemoryStream stream) =>
        Encoding.Latin1.GetString(stream.ToArray()).Split("\r\n").Count(line => line.StartsWith("HTTP/", StringComparison.Ordinal));

    private ITransferHook Hook() => HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;

    /// <summary>A context as <c>-D file</c> alone makes it: the header output and the dump output are the one stream.</summary>
    private static TransferContext Context(MemoryStream dump, DateTimeOffset now) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        HeaderOutput = dump,
        DumpHeaderOutput = dump,
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(now),
    };

    /// <summary>The header output <c>-i</c> with <c>-D</c> makes: every write goes to both streams.</summary>
    private sealed class TeeOfBoth(Stream first, Stream second) : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
            first.Flush();
            second.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            first.Write(buffer, offset, count);
            second.Write(buffer, offset, count);
        }
    }
}
