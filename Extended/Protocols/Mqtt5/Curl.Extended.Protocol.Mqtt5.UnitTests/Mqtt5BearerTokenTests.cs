using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Mqtt5;

/// <summary>
/// Checks that only <c>mqtt5+ws://</c>, whose opening handshake has a field for it, takes <c>--oauth2-bearer</c>, <c>-H</c> and <c>-b</c> (BL-7725, BL-7735, ADR-2058).
/// </summary>
[TestClass]
public sealed class Mqtt5BearerTokenTests
{
    [TestMethod]
    [DataRow("mqtt5")]
    [DataRow("mqtt5s")]
    public async Task ExecuteAsync_ABearerTokenWithoutAFieldForIt_FailsWithExit4AndOpensNoConnection(string scheme)
    {
        RecordingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, scheme, "t0ken");

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"{scheme}:// does not support --oauth2-bearer", result.ErrorMessage);
        Assert.AreEqual(0, connector.Connects);
    }

    [TestMethod]
    [DataRow("mqtt5", null)]
    [DataRow("mqtt5s", null)]
    [DataRow("mqtt5+ws", "t0ken")]
    public async Task ExecuteAsync_NoTokenOrAFieldForIt_GoesOnToConnect(string scheme, string? token)
    {
        RecordingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, scheme, token);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    [TestMethod]
    [DataRow("mqtt5", "-H/--header")]
    [DataRow("mqtt5s", "-H/--header")]
    [DataRow("mqtt5", "-b/--cookie")]
    [DataRow("mqtt5s", "-b/--cookie")]
    public async Task ExecuteAsync_AHeaderOrCookieWithoutAFieldForIt_FailsWithExit4AndOpensNoConnection(string scheme, string option)
    {
        RecordingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, scheme, HeaderOrCookie(option));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"{scheme}:// does not support {option}", result.ErrorMessage);
        Assert.AreEqual(0, connector.Connects);
    }

    [TestMethod]
    [DataRow("-H/--header")]
    [DataRow("-b/--cookie")]
    public async Task ExecuteAsync_AHeaderOrCookieOverWebSocket_GoesOnToConnect(string option)
    {
        RecordingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "mqtt5+ws", HeaderOrCookie(option));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    private static HttpRequestOptions HeaderOrCookie(string option) =>
        option == "-H/--header" ? new HttpRequestOptions { Headers = ["X-A: 1"] } : new HttpRequestOptions { CookieStrings = "a=1" };

    private static Task<TransferResult> RunAsync(IConnector connector, string scheme, string? token) =>
        RunAsync(connector, scheme, new HttpRequestOptions { BearerToken = token });

    private static async Task<TransferResult> RunAsync(IConnector connector, string scheme, HttpRequestOptions http) =>
        await new Mqtt5SchemeHandler(connector).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(scheme + "://broker/topic"),
            Output = new MemoryStream(),
            Http = http,
        });

    private sealed class RecordingFailingConnector : IConnector
    {
        public int Connects { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Connects++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "no server"));
        }
    }
}
