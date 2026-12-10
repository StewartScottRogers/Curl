using Curl.Api;
using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins an <c>scp://</c> upload from <see cref="CurlClient" /> through the managed engine to the SSH handler's
/// <c>C</c> line and body, over the in-memory SSH server, so the declared size <c>scp</c> needs reaches the wire
/// (BL-6605 added <c>scp</c> to the schemes whose upload declares its length; BL-6607 tests the whole path).
/// </summary>
[TestClass]
public sealed class ScpUploadThroughCurlApiTests
{
    private const string User = "user";

    private const string Password = "secret";

    private const string Url = $"scp://{User}:{Password}@127.0.0.1:2222/up.txt";

    private static readonly byte[] Body = "hello scp upload"u8.ToArray();

    [TestMethod]
    public async Task SendAsync_BytesBodyToScp_SendsACLineWithTheBodysLengthAndTheServerReceivesTheBytes()
    {
        InMemorySshServer server = new(User, Password);

        await SendAsync(server, CurlContent.FromBytes(Body));

        await server.WhenSessionsEndAsync();
        CollectionAssert.Contains(server.Events.ToArray(), $"scp C0644 {Body.Length} up.txt");
        CollectionAssert.AreEqual(Body, server.Files["/up.txt"]);
    }

    [TestMethod]
    public async Task SendAsync_SeekableStreamBodyToScp_SendsACLineWithTheRemainingLengthAndTheServerReceivesTheBytes()
    {
        InMemorySshServer server = new(User, Password);
        using MemoryStream stream = new([.. "skipped"u8.ToArray(), .. Body]) { Position = "skipped".Length };

        await SendAsync(server, CurlContent.FromStream(stream));

        await server.WhenSessionsEndAsync();
        CollectionAssert.Contains(server.Events.ToArray(), $"scp C0644 {Body.Length} up.txt");
        CollectionAssert.AreEqual(Body, server.Files["/up.txt"]);
    }

    [TestMethod]
    public async Task SendAsync_StreamBodyOfUnknownLengthToScp_FailsWithTheKnownFileSizeError()
    {
        InMemorySshServer server = new(User, Password);
        using NonSeekableStream stream = new(Body);

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(() => SendAsync(server, CurlContent.FromStream(stream)));

        StringAssert.Contains(failure.Message, "SCP requires a known file size for upload");
        Assert.IsFalse(server.Files.ContainsKey("/up.txt"));
    }

    private static async Task SendAsync(InMemorySshServer server, CurlContent body)
    {
        await using ManagedCurlEngine engine = new(TimeProvider.System, (_, _, _) => new ProtocolDispatcher(
            EngineComposition.CreateProtocolHandlers(server, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "no udp"), new PassThroughTlsProvider(), new LoopbackDnsResolver())),
            readEnvironmentVariable: _ => null);
        await using CurlClient client = new(engine);

        _ = await client.SendAsync(new CurlRequest(HttpMethod.Put, Url) { Body = body }, CancellationToken.None);
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
