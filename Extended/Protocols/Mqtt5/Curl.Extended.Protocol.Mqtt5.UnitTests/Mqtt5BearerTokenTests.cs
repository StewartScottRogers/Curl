using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Mqtt5;

/// <summary>
/// Checks that only <c>mqtt5+ws://</c>, whose opening handshake has a field for it, takes <c>--oauth2-bearer</c> (BL-7725, ADR-2058).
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

    private static async Task<TransferResult> RunAsync(IConnector connector, string scheme, string? token) =>
        await new Mqtt5SchemeHandler(connector).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(scheme + "://broker/topic"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { BearerToken = token },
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
