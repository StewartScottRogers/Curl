using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-189 (ADR-1596): the token and device authorization endpoints are asked over TLS that checks the server
/// whatever the transfer's <c>-k</c> says (<see cref="ConnectTarget.IgnoresInsecure" />), so an endpoint whose certificate
/// does not verify fails the transfer with exit 60 before the client secret is sent, and the transfer is never made.
/// </summary>
[TestClass]
public sealed class FitnessExt189Tests
{
    private const string CertificateProblem = "SSL certificate problem: self-signed certificate";

    [TestMethod]
    public async Task ExecuteAsync_ClientCredentials_AsksTheTokenEndpointOverTlsThatIgnoresInsecure()
    {
        var connector = new TargetRecordingConnector(ConnectResult.Connected(new RecordedConnection(FlowResponses.Token("AT"))));

        var result = await RunAsync(connector, ("oauth2-client-credentials", "https://127.0.0.1:27013/token"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        var target = connector.Targets.Single();
        Assert.IsTrue(target.UseTls);
        Assert.IsTrue(target.IgnoresInsecure);
    }

    [TestMethod]
    public async Task ExecuteAsync_ClientCredentialsWhenTheTokenEndpointsCertificateFails_FailsWithExit60AndSendsNothing()
    {
        var connector = new TargetRecordingConnector(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, CertificateProblem));
        var transferMade = false;

        var result = await RunAsync(connector, next: () => transferMade = true, ("oauth2-client-credentials", "https://127.0.0.1:27013/token"));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.IsFalse(transferMade);
        Assert.IsTrue(connector.Targets.Single().IgnoresInsecure);
    }

    [TestMethod]
    public async Task ExecuteAsync_DeviceWhenTheDeviceEndpointsCertificateFails_FailsWithExit60BeforeTheTokenEndpointIsAsked()
    {
        var connector = new TargetRecordingConnector(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, CertificateProblem));
        var transferMade = false;

        var result = await RunAsync(
            connector,
            next: () => transferMade = true,
            ("oauth2-device", "https://127.0.0.1:27013/token"),
            ("oauth2-device-url", "https://127.0.0.1:27013/device"));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.IsFalse(transferMade);
        var target = connector.Targets.Single();
        Assert.AreEqual(27013, target.Port);
        Assert.IsTrue(target.IgnoresInsecure);
    }

    [TestMethod]
    public void RouteTo_PlainHttpLoopbackEndpoint_UsesNoTlsAndStillIgnoresInsecure()
    {
        var target = new OAuth2HttpClient(new RecordedConnector(new RecordedConnection(null))).RouteTo(new Uri("http://127.0.0.1:27012/token")).Target;

        Assert.IsFalse(target.UseTls);
        Assert.IsTrue(target.IgnoresInsecure);
    }

    private static Task<TransferResult> RunAsync(TargetRecordingConnector connector, params (string Name, string Value)[] flowOptions) =>
        RunAsync(connector, () => { }, flowOptions);

    private static async Task<TransferResult> RunAsync(
        TargetRecordingConnector connector, Action next, params (string Name, string Value)[] flowOptions)
    {
        (string Name, string Value)[] options =
            [.. flowOptions, ("oauth2-client-id", "cid"), ("oauth2-client-secret", "UNVERIFIEDSECRET"), ("oauth2-token-cache", "")];
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(options))!;

        return await hook.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("http://127.0.0.1:27012/echo"), Output = new MemoryStream() },
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            _ =>
            {
                next();
                return ValueTask.FromResult(TransferResult.Success(0));
            });
    }

    /// <summary>A fake <see cref="IConnector" /> that answers every connect with one result and records every target.</summary>
    private sealed class TargetRecordingConnector(ConnectResult result) : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(result);
        }
    }
}
