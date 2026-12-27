using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines of an HTTP/1.1 upload that is given up while it is being sent, because its 401 or 407 is
/// answered with a second request, to those curl 8.24.0 writes on Windows and Linux (measured, BL-7412 Notes). The server
/// takes the head and the first piece of the body, answers, and takes nothing more.
/// </summary>
[TestClass]
public sealed class RunningUploadAuthRetryVerboseTests
{
    private const string Digest = "Digest realm=\"r\"";

    private const string RewindLine = "* Need to rewind upload for next request";

    private const string TossedAwayLine = "* Keep sending data to get tossed away";

    /// <summary>What the first write holds: the head and the first piece of the body (curl's upload buffer).</summary>
    private const int FirstWrite = 65536;

    [TestMethod]
    [DataRow(false, Digest, "", DisplayName = "a 401")]
    [DataRow(false, "Negotiate", "NEGOTIATE send, ", DisplayName = "a 401 that offers Negotiate")]
    [DataRow(true, Digest, "", DisplayName = "a 407")]
    public async Task ExecuteAsync_ChallengeThatKeepsTheConnection_SaysHowMuchIsNotSent(bool byProxy, string challenge, string prefix)
    {
        byte[] content = new byte[200_000];

        (string[] lines, int sent) = await LinesAfterTheHeadersAsync(new BytesBody(content, "a/b"), byProxy, challenge);

        CollectionAssert.AreEqual(new[] { RewindLine, $"* {prefix}close instead of sending {content.Length - sent} more bytes", TossedAwayLine }, lines, string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeDuringAChunkedUpload_DoesNotKnowHowMuchIsNotSent()
    {
        (string[] lines, _) = await LinesAfterTheHeadersAsync(new StreamBody(new MemoryStream(new byte[400_000]), null, "a/b"), byProxy: false, Digest);

        CollectionAssert.AreEqual(new[] { RewindLine, "* close instead of sending unknown amount of more bytes", TossedAwayLine }, lines, string.Join(" | ", lines));
    }

    [TestMethod]
    [DataRow(200_000, "Connection: close\r\n", DisplayName = "the response closes the connection")]
    [DataRow(FirstWrite, "", DisplayName = "fewer than 2000 bytes are left, the head's length")]
    public async Task ExecuteAsync_ChallengeWithNothingToClose_OnlyKeepsSending(int length, string connectionHeader)
    {
        (string[] lines, _) = await LinesAfterTheHeadersAsync(new BytesBody(new byte[length], "a/b"), byProxy: false, Digest, connectionHeader);

        CollectionAssert.AreEqual(new[] { RewindLine, TossedAwayLine }, lines, string.Join(" | ", lines));
    }

    /// <summary>Gives the lines between the challenge's last header and its empty line, and how many bytes of the body went out.</summary>
    private static async Task<(string[] Lines, int Sent)> LinesAfterTheHeadersAsync(HttpRequestBody body, bool byProxy, string challenge, string connectionHeader = "")
    {
        string head = $"HTTP/1.1 {(byProxy ? "407 X\r\nProxy" : "401 X\r\nWWW")}-Authenticate: {challenge}\r\n{connectionHeader}Content-Length: 4\r\n\r\n";
        GatedConnection challenged = new(Encoding.Latin1.GetBytes(head + "nope"), FirstWrite, FirstWrite) { StallsWritesOnceReleased = true };
        TurnTakingConnection answered = new(FirstWrite, "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok");
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:29084/p"),
            Output = new MemoryStream(),
            Credentials = byProxy ? null : new NetworkCredential("u", "p"),
            Events = events,
            Http = new HttpRequestOptions
            {
                AuthSchemes = HttpAuthSchemes.Any,
                Body = body,
                ForwardProxy = byProxy ? new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 29085, new NetworkCredential("pu", "pp")) : null,
                Headers = ["Expect:"],
            },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(challenged, answered), new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any)
            .ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        string[] lines = [.. events.Events.Select(line => line.TrimEnd('\r', '\n')).SkipWhile(line => line != "< Content-Length: 4").Skip(1).TakeWhile(line => line != "< ")];
        return (lines, challenged.Written.Length - (challenged.Written.AsSpan().IndexOf("\r\n\r\n"u8) + 4));
    }
}
