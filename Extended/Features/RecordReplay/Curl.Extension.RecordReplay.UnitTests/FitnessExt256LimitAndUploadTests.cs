using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.RecordReplay.UnitTests;

/// <summary>EXT-256 (BL-7285): a replay honours <c>--max-filesize</c>, and a <c>-T</c> upload is answered only by its own content.</summary>
[TestClass]
public sealed class FitnessExt256LimitAndUploadTests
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
    [DataRow(null, CurlExitCode.Ok, 5)]
    [DataRow(0L, CurlExitCode.Ok, 5)]
    [DataRow(5L, CurlExitCode.Ok, 5)]
    [DataRow(4L, CurlExitCode.FilesizeExceeded, 0)]
    public async Task ExecuteAsync_Replay_RefusesARecordedBodyOverMaxFileSize(long? limit, CurlExitCode expected, int written)
    {
        await RecordAsync(new MemoryStream(), upload: null);
        MemoryStream output = new();

        TransferResult result = await ReplayAsync(output, upload: null, limit);

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(written, output.Length);
        Assert.AreEqual(expected == CurlExitCode.Ok ? null : "Maximum file size exceeded", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_Replay_AnswersAnUploadOnlyWithItsOwnContent(bool seekable)
    {
        string sent = await RecordAsync(new MemoryStream(), Upload("u1", seekable));

        TransferResult same = await ReplayAsync(new MemoryStream(), Upload("u1", seekable), limit: null);
        TransferResult other = await ReplayAsync(new MemoryStream(), Upload("u2", seekable), limit: null);

        Assert.AreEqual("u1", sent);
        Assert.AreEqual(CurlExitCode.Ok, same.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, other.ExitCode);
    }

    private static Stream Upload(string content, bool seekable)
    {
        MemoryStream bytes = new(Encoding.ASCII.GetBytes(content));
        return seekable ? bytes : new PipeLikeStream(bytes);
    }

    // Records a five-byte response and gives back the upload the handler was left to read.
    private async Task<string> RecordAsync(Stream output, Stream? upload)
    {
        string sent = string.Empty;
        await Hook(RecordReplayExtension.RecordOption).ExecuteAsync(Context(output, upload, null), async context =>
        {
            if (context.Upload is { } stream)
            {
                using StreamReader reader = new(stream, Encoding.ASCII, leaveOpen: true);
                sent = await reader.ReadToEndAsync();
            }

            await context.Output.WriteAsync("12345"u8.ToArray());
            return TransferResult.Success(5) with { Report = new TransferReport { ResponseCode = 200 } };
        });
        return sent;
    }

    private async Task<TransferResult> ReplayAsync(Stream output, Stream? upload, long? limit) =>
        await Hook(RecordReplayExtension.ReplayOption).ExecuteAsync(Context(output, upload, limit), _ => throw new AssertFailedException("The server was contacted."));

    private ITransferHook Hook(ExtensionOption option) =>
        RecordReplayExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { [option.Name] = _directory }))!;

    private static TransferContext Context(Stream output, Stream? upload, long? limit) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = output,
        Upload = upload,
        MaxFileSize = limit,
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions(),
    };

    /// <summary>Standard input as a pipe gives it: readable once, with no size and no seeking.</summary>
    private sealed class PipeLikeStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
