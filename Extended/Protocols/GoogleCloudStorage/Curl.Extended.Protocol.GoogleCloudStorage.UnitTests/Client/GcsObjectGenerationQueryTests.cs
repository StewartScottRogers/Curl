using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>
/// The URL's query on an object download and upload (EXT-134): Cloud Storage's "GET Object" takes <c>generation</c> and
/// the other query parameters, and a PUT of an ACL takes it too, so <c>gs://bucket/object?generation=N</c> sends them, and the V4
/// signing process's canonical query string includes them.
/// </summary>
[TestClass]
public sealed class GcsObjectGenerationQueryTests
{
    private const string Emulator = "http://emulator:4443";

    [TestMethod]
    public async Task ExecuteAsync_DownloadWithGeneration_SendsTheQuery()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok("old"));
        MemoryStream output = new();

        TransferResult result = await Run(connector, Context("gs://bkt/obj?generation=1700000000000001", output));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("old", Encoding.UTF8.GetString(output.ToArray()));
        Assert.StartsWith("GET /bkt/obj?generation=1700000000000001 HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOfAGenerationsAcl_SendsTheQuery()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok(string.Empty));

        TransferResult result = await Run(connector, Context("gs://bkt/obj2?acl&generation=5", new MemoryStream(), upload: "abc"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.StartsWith("PUT /bkt/obj2?acl=&generation=5 HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_DownloadWithSeveralParameters_SendsThemDecodedAndReEncoded()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok("x"));

        await Run(connector, Context("gs://bkt/obj?generation=7&userProject=a%20b", new MemoryStream()));

        Assert.StartsWith("GET /bkt/obj?generation=7&userProject=a%20b HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_DownloadWithoutQuery_SendsNone()
    {
        QueuedGcsConnector connector = new(QueuedGcsConnector.Ok("x"));

        await Run(connector, Context("gs://bkt/obj", new MemoryStream()));

        Assert.StartsWith("GET /bkt/obj HTTP/1.1\r\n", connector.Connections[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_DownloadWithGenerationAndHmacKey_SignsTheQuery()
    {
        QueuedGcsConnector withQuery = new(QueuedGcsConnector.Ok("x"));
        QueuedGcsConnector withoutQuery = new(QueuedGcsConnector.Ok("x"));
        NetworkCredential key = new("GOOGID", "secret");

        await Run(withQuery, Context("gs://bkt/obj?generation=5", new MemoryStream(), key));
        await Run(withoutQuery, Context("gs://bkt/obj", new MemoryStream(), key));

        Assert.StartsWith("GET /bkt/obj?generation=5 HTTP/1.1\r\n", withQuery.Connections[0].Written);
        Assert.AreNotEqual(SignatureOf(withoutQuery.Connections[0].Written), SignatureOf(withQuery.Connections[0].Written));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOfAGenerationsAclWithHmacKey_SignsTheQuery()
    {
        QueuedGcsConnector withQuery = new(QueuedGcsConnector.Ok(string.Empty));
        QueuedGcsConnector withoutQuery = new(QueuedGcsConnector.Ok(string.Empty));
        NetworkCredential key = new("GOOGID", "secret");

        await Run(withQuery, Context("gs://bkt/obj?acl&generation=5", new MemoryStream(), key, "abc"));
        await Run(withoutQuery, Context("gs://bkt/obj", new MemoryStream(), key, "abc"));

        Assert.AreNotEqual(SignatureOf(withoutQuery.Connections[0].Written), SignatureOf(withQuery.Connections[0].Written));
    }

    private static string SignatureOf(string request)
    {
        int start = request.IndexOf("Signature=", StringComparison.Ordinal) + "Signature=".Length;
        return request[start..request.IndexOf("\r\n", start, StringComparison.Ordinal)];
    }

    private static ValueTask<TransferResult> Run(QueuedGcsConnector connector, TransferContext context) =>
        new GcsProtocolHandler(connector, name => name == "STORAGE_EMULATOR_HOST" ? Emulator : null).ExecuteAsync(context);

    private static TransferContext Context(string url, Stream output, NetworkCredential? credentials = null, string? upload = null) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = output,
        Credentials = credentials,
        Upload = upload is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(upload)),
        TimeProvider = new FixedTimeProvider(),
    };

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
