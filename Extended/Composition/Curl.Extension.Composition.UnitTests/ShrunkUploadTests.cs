using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>
/// Runs a <c>-T</c> file that shrinks during the transfer through every extended protocol that uploads (BL-7511, ADR-2004):
/// each ends with exit 26 and curl's message, and sends none of the shortened file.
/// </summary>
[TestClass]
public sealed class ShrunkUploadTests
{
    private const string Content = "[\"event\",1]";

    [TestMethod]
    [DataRow("amqp://h/v/q")]
    [DataRow("amqp1://h/q")]
    [DataRow("coap://h/r")]
    [DataRow("grpc://h/helloworld.Greeter/SayHello")]
    [DataRow("kafka://h/orders")]
    [DataRow("memcached://h/set/k")]
    [DataRow("mqtt5://h/t")]
    [DataRow("mqtt5+ws://h/t")]
    [DataRow("nats://h/foo")]
    [DataRow("oci://h/alpine:3")]
    [DataRow("redis://h/SET/k")]
    [DataRow("signalr://h/hub")]
    [DataRow("socketio://h/")]
    [DataRow("stomp://h/queue/a")]
    [DataRow("syslog://h/")]
    [DataRow("webtransport://h/echo")]
    [DataRow("xmpp://h/romeo@example.net")]
    [DataRow("s3://b/k")]
    [DataRow("gs://b/k")]
    [DataRow("az://account.blob.core.windows.net/c/k")]
    [DataRow("abfs://fs@account.dfs.core.windows.net/k")]
    public async Task ExecuteAsync_AnUploadThatEndsBeforeItsLength_FailsWithExit26AndSendsNoneOfIt(string url)
    {
        EndedNetwork network = new();
        CurlUrl parsed = CurlUrl.Parse(url);
        IProtocolHandler handler = ExtendedProtocolHandlers
            .Create(new ProtocolHandlerServices(network, network, null!, null!, ReadEnvironmentVariable: CredentialOf))
            .Single(candidate => candidate.SupportedSchemes.Contains(parsed.Scheme));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = parsed,
            Output = new MemoryStream(),
            Upload = new ShrunkStream(),
        });

        Assert.AreEqual(
            (CurlExitCode.ReadError, "client read function EOF fail, only 11/21 of needed bytes read"),
            (result.ExitCode, result.ErrorMessage));
        Assert.DoesNotContain("event", network.Sent);
    }

    private static string? CredentialOf(string name) => name switch
    {
        "AWS_REGION" => "us-east-1",
        _ => null,
    };

    // A file cut to its content after the transfer started: it still states ten bytes more.
    private sealed class ShrunkStream() : MemoryStream(Encoding.ASCII.GetBytes(Content))
    {
        public override long Length => Content.Length + 10;
    }

    // Takes every connection and every byte, and says nothing but yes to a WebSocket upgrade.
    private sealed class EndedNetwork : IConnector, IDatagramConnector, IConnection
    {
        private const string KeyHeader = "Sec-WebSocket-Key: ";

        private readonly MemoryStream sent = new();

        private byte[] answer = [];

        public string Sent => Encoding.Latin1.GetString(sent.ToArray());

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(this));

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "reached the network"));

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int length = Math.Min(buffer.Length, answer.Length);
            answer.AsSpan(0, length).CopyTo(buffer.Span);
            answer = answer[length..];
            return ValueTask.FromResult(length);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            sent.Write(buffer.Span);
            string text = Encoding.Latin1.GetString(buffer.Span);
            if (text.IndexOf(KeyHeader, StringComparison.OrdinalIgnoreCase) is >= 0 and var start)
            {
                string key = text[(start + KeyHeader.Length)..].Split("\r\n")[0];
                string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                answer = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Protocol: mqtt\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
