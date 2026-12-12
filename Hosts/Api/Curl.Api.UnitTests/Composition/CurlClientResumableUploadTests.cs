using System.Text;
using Curl.Api.RequestBodies;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

/// <summary>
/// A <c>resumable-upload</c> through <see cref="CurlClient"/> resumes after a broken connection from the server's offset,
/// as the console does (BL-6731, the Surly book's report of 2026-12-11T1720): the real managed engine and the real
/// resumable-upload hook, whose requests go to an in-process tus stand-in in place of curl's HTTP handler, so nothing is
/// sent. The stand-in reads the first <c>PATCH</c> whole, keeps 40 of its 110 bytes and breaks the connection.
/// </summary>
[TestClass]
public sealed class CurlClientResumableUploadTests
{
    private const int Kept = 40;

    private static readonly byte[] Content = [.. Enumerable.Range(0, 110).Select(index => (byte)('a' + (index % 26)))];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendAsync_ByteArrayBodyBrokenAfterTheFirstPatch_ResumesWithHeadAndPatchFromTheServersOffset()
    {
        await AssertResumesAsync(Content);
    }

    [TestMethod]
    public async Task SendAsync_SeekableStreamBodyBrokenAfterTheFirstPatch_ResumesFromTheServersOffset()
    {
        using MemoryStream stream = new(Content);

        await AssertResumesAsync(CurlContent.FromStream(stream, Content.Length));
    }

    [TestMethod]
    public async Task SendAsync_FileBodyBrokenAfterTheFirstPatch_ResumesFromTheServersOffset()
    {
        string path = Path.Combine(Path.GetTempPath(), $"curl-api-bl6731-{Guid.NewGuid():N}.txt");
        await File.WriteAllBytesAsync(path, Content, TestContext.CancellationToken);
        try
        {
            await using FileStream file = File.OpenRead(path);

            await AssertResumesAsync(CurlContent.FromStream(file));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task SendAsync_NonSeekableStreamBodyWithALength_IsBufferedAndResumesFromTheServersOffset()
    {
        // The seek callback answers CantSeek, so the hook copies the body up front, as the console copies stdin.
        using ScriptedStream stream = new(Content) { Seekable = false };

        await AssertResumesAsync(CurlContent.FromStream(stream, Content.Length));
    }

    [TestMethod]
    public async Task SendAsync_NonSeekableStreamBodyOfUnknownLength_IsBufferedAndResumesFromTheServersOffset()
    {
        using ScriptedStream stream = new(Content) { Seekable = false };

        await AssertResumesAsync(CurlContent.FromStream(stream));
    }

    private async Task AssertResumesAsync(CurlContent body)
    {
        TusStandIn server = new();
        ExtensionHookActivation hooks = new([values => ThroughStandIn(values, server)], [], [], []);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], hooks);
        CurlRequest request = new(HttpMethod.Put, "http://127.0.0.1:9/tus/report.txt")
        {
            Body = body,
            ExtensionOptions = [new("resumable-upload", null)],
        };

        CurlResponse response = await client.SendAsync(request, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        Assert.AreEqual(204, response.StatusCode);
        CollectionAssert.AreEqual(new[] { "OPTIONS", "POST", "PATCH", "HEAD", "PATCH" }, server.Methods);
        CollectionAssert.AreEqual(Content, server.Received.ToArray());
        CollectionAssert.AreEqual(Content[Kept..], server.LastPatch);
    }

    private static ITransferHook? ThroughStandIn(ExtensionOptionValues values, TusStandIn server) =>
        ExtensionTransferHookCatalogue.Entries.Select(activate => activate(values)).FirstOrDefault(hook => hook is not null) is { } resumable
            ? new StandInHook(resumable, server)
            : null;

    /// <summary>The resumable-upload hook with the stand-in as the rest of curl's transfer.</summary>
    private sealed class StandInHook(ITransferHook resumable, TusStandIn server) : ITransferHook
    {
        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
            resumable.ExecuteAsync(context, server.AnswerAsync);
    }

    /// <summary>A tus 1.0 server that keeps <see cref="Kept"/> bytes of the first PATCH and breaks its connection.</summary>
    private sealed class TusStandIn
    {
        public List<string> Methods { get; } = [];

        public MemoryStream Received { get; } = new();

        public byte[] LastPatch { get; private set; } = [];

        public async ValueTask<TransferResult> AnswerAsync(ITransferContext context)
        {
            string method = context.Http?.CustomMethod ?? (context.NoBody ? "HEAD" : "GET");
            Methods.Add(method);
            return method switch
            {
                "OPTIONS" => await RespondAsync(context, 204, "Tus-Resumable: 1.0.0", "Tus-Version: 1.0.0", "Tus-Extension: creation"),
                "POST" => await RespondAsync(context, 201, "Location: /files/1", "Tus-Resumable: 1.0.0"),
                "HEAD" => await RespondAsync(context, 200, $"Upload-Offset: {Received.Length}", "Tus-Resumable: 1.0.0"),
                _ => await PatchAsync(context),
            };
        }

        private async ValueTask<TransferResult> PatchAsync(ITransferContext context)
        {
            MemoryStream read = new();
            await context.Upload!.CopyToAsync(read);
            LastPatch = read.ToArray();
            bool first = Methods.Count(method => method == "PATCH") == 1;
            Received.Write(LastPatch, 0, first ? Kept : LastPatch.Length);
            return first
                ? TransferResult.Failure(CurlExitCode.SendError, "Connection reset")
                : await RespondAsync(context, 204, $"Upload-Offset: {Received.Length}", "Tus-Resumable: 1.0.0");
        }

        private static async ValueTask<TransferResult> RespondAsync(ITransferContext context, int status, params string[] headers)
        {
            List<KeyValuePair<string, string>> fields = [.. headers.Select(line => new KeyValuePair<string, string>(line[..line.IndexOf(':')], line[(line.IndexOf(':') + 2)..]))];
            await context.HeaderOutput!.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} R\r\n{string.Concat(headers.Select(line => line + "\r\n"))}\r\n"));
            return TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, ResponseHeaders = fields } };
        }
    }
}
