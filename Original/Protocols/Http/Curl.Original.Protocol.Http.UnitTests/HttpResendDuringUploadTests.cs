using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpProtocolHandler" /> to libcurl 8.24.0 for a <c>401</c> that is answered with a resend while
/// <c>CURLOPT_KEEP_SENDING_ON_ERROR</c> would have the upload go on: the rest of the first request's body is given up, and
/// the resend carries the whole body (measured, BL-7410 Notes).
/// </summary>
[TestClass]
public sealed class HttpResendDuringUploadTests
{
    private const string ChallengeHead = "HTTP/1.1 401 X\r\nWWW-Authenticate: Basic realm=\"r\"\r\nContent-Length: 4\r\n\r\n";

    private static readonly byte[] Content = [.. Enumerable.Range(0, 300_000).Select(i => (byte)((i / 1000) + (i % 3)))];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(false, DisplayName = "A write is held up")]
    [DataRow(true, DisplayName = "A read of the body is pending")]
    public async Task ExecuteAsync_ChallengedDuringAnUploadKeptSendingOnError_GivesItUpAndResendsTheWholeBody(bool readIsPending)
    {
        ChallengingConnection challenged = new();
        ScriptedConnection answered = new(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok"), 65536);
        SlowReadStream body = new(Content) { WaitsOnSecondRead = readIsPending };
        challenged.ResponseRead = body.Resume;
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18260/p"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            CancellationToken = TestContext.CancellationToken,
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Any,
                Body = new StreamBody(body, Content.Length, "a/b"),
                Headers = ["Expect:"],
                KeepSendingOnError = true,
            },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(challenged, answered), new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any)
            .ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        byte[] first = BodyOf(challenged.Written);
        byte[] second = BodyOf(answered.Written);
        Diagnostics.Assert("exit code, first body, second body", $"Ok, under {Content.Length}, {Content.Length}", $"{result.ExitCode}, {first.Length}, {second.Length}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsLessThan(Content.Length, first.Length);
        CollectionAssert.AreEqual(Content[..first.Length], first);
        CollectionAssert.AreEqual(Content, second);
    }

    private static byte[] BodyOf(byte[] request) => request[(request.AsSpan().IndexOf("\r\n\r\n"u8) + 4)..];

    /// <summary>
    /// A server that takes the request head, with the first piece of the body, answers <c>401</c>, and takes the rest only once
    /// its response has been read to the end.
    /// </summary>
    private sealed class ChallengingConnection : IConnection
    {
        private readonly Queue<string> parts = new([ChallengeHead, "nope"]);

        private readonly MemoryStream written = new();

        private readonly TaskCompletionSource responseRead = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets or sets what is done once the response has been read to the end.</summary>
        public Action? ResponseRead { get; set; }

        public byte[] Written => written.ToArray();

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!parts.TryDequeue(out string? part))
            {
                return ValueTask.FromResult(0);
            }

            if (parts.Count == 0)
            {
                responseRead.TrySetResult();
                ResponseRead?.Invoke();
            }

            return ValueTask.FromResult(Encoding.Latin1.GetBytes(part, buffer.Span));
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (written.Length > 0)
            {
                await responseRead.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            written.Write(buffer.Span);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A body whose second read can be made to wait until the test lets it go on.</summary>
    private sealed class SlowReadStream(byte[] content) : MemoryStream(content)
    {
        private readonly TaskCompletionSource resumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int reads;

        public bool WaitsOnSecondRead { get; init; }

        public void Resume() => resumed.TrySetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (++reads == 2 && WaitsOnSecondRead)
            {
                await resumed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return Read(buffer.Span);
        }
    }
}
