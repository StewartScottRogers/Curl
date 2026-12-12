using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Api.Callbacks;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// BL-6733 (a): an extension's -v info lines reach CurlRequest.Debug and its write-out values reach CurlResponse.ExtensionResults.
[TestClass]
public sealed class CurlRequestExtensionResultsTests
{
    private const string ExtensionUrl = "example-extension://host/";

    private static readonly KeyValuePair<string, string>[] CacheHeaders =
    [
        new("Cache-Status", "ExampleCache; hit; ttl=30"),
        new("Priority", "u=1, i"),
    ];

    [TestMethod]
    public async Task SendAsync_StructuredFields_TheDebugCallbackHearsTheHooksInfoLines()
    {
        StringBuilder text = new();
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [new HeaderAnsweringHandler()], ExtensionHookActivation.Registered);
        CurlRequest request = new(HttpMethod.Get, ExtensionUrl)
        {
            ExtensionOptions = [new("structured-fields", null)],
            Debug = (type, data) =>
            {
                if (type == CurlInfoType.Text)
                {
                    text.Append(Encoding.UTF8.GetString(data));
                }

                return 0;
            },
        };

        CurlResponse response = await client.SendAsync(request, CancellationToken.None);
        await response.Body.CopyToAsync(Stream.Null);
        await response.Body.DisposeAsync();

        StringAssert.Contains(text.ToString(), "Structured field Cache-Status: List of 1");
        StringAssert.Contains(text.ToString(), "Structured field Priority: Dictionary of 2");
    }

    [TestMethod]
    public async Task SendAsync_StructuredFields_TheResponseCarriesTheHooksValuesOnceTheBodyEnds()
    {
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [new HeaderAnsweringHandler()], ExtensionHookActivation.Registered);

        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = [new("structured-fields", null)] },
            CancellationToken.None);
        await response.Body.CopyToAsync(Stream.Null);
        await response.Body.DisposeAsync();

        Assert.IsTrue(response.ExtensionResults.ContainsKey("structured_fields"));
        Assert.IsTrue(response.ExtensionResults.ContainsKey("structured_field.priority"));
        Assert.AreEqual(response.ExtensionResults["structured_field.priority"], response.Info.ExtensionResults["structured_field.priority"]);
    }

    [TestMethod]
    public async Task SendAsync_StructuredFieldsOverLoopbackHttp_TheDebugCallbackAndTheResponseBothGetTheHooksOutput()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        Task server = AnswerOnceAsync(listener);
        StringBuilder text = new();
        await using CurlClient client = CurlClient.Create();
        CurlRequest request = new(HttpMethod.Get, $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/")
        {
            ExtensionOptions = [new("structured-fields", null)],
            Debug = (type, data) =>
            {
                if (type == CurlInfoType.Text)
                {
                    text.Append(Encoding.UTF8.GetString(data));
                }

                return 0;
            },
        };

        CurlResponse response = await client.SendAsync(request, CancellationToken.None);
        await response.Body.CopyToAsync(Stream.Null);
        await response.Body.DisposeAsync();
        await server;

        StringAssert.Contains(text.ToString(), "Structured field Priority: Dictionary of 2");
        Assert.AreEqual("Dictionary of 2: u=Integer 1; i=Boolean true", response.ExtensionResults["structured_field.priority"]);
    }

    private static async Task AnswerOnceAsync(TcpListener listener)
    {
        using TcpClient peer = await listener.AcceptTcpClientAsync();
        await using NetworkStream stream = peer.GetStream();
        byte[] buffer = new byte[4096];
        _ = await stream.ReadAsync(buffer);
        await stream.WriteAsync("HTTP/1.1 200 OK\r\nCache-Status: ExampleCache; hit; ttl=30\r\nPriority: u=1, i\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"u8.ToArray());
    }

    [TestMethod]
    public async Task SendAsync_WithoutAnExtensionOption_HasNoExtensionResults()
    {
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [new HeaderAnsweringHandler()], ExtensionHookActivation.Registered);

        CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, ExtensionUrl), CancellationToken.None);
        await response.Body.DisposeAsync();

        Assert.AreEqual(0, response.ExtensionResults.Count);
        Assert.AreEqual(0, response.Info.ExtensionResults.Count);
    }

    private sealed class HeaderAnsweringHandler : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["example-extension"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseHeaders = CacheHeaders } });
    }
}
