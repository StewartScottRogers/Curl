using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>BL-7105: under <c>--ssl-reqd</c> an <c>oci://</c> transfer opens no connection without TLS (ADR-1752).</summary>
[TestClass]
public sealed class OciSslRequiredTests
{
    private const string PlainChallenge = "401 Unauthorized\r\nWWW-Authenticate: Bearer realm=\"http://auth.example/token\"";
    private const string PlainRedirect = "307 Temporary Redirect\r\nLocation: http://storage.example/blob";

    [TestMethod]
    [DataRow(PlainChallenge, "auth.example:80")]
    [DataRow(PlainRedirect, "storage.example:80")]
    public async Task ExecuteAsync_SslRequiredAndAPlainHop_FailsWithExit64WithoutOpeningIt(string answer, string plainHost)
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(answer));

        TransferResult result = await PullAsync(connector, TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, $"Requested SSL level failed: {plainHost} is not TLS, which --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.HasCount(1, connector.Targets);
        Assert.IsTrue(connector.Targets[0].UseTls);
    }

    [TestMethod]
    public async Task ExecuteAsync_NotRequired_FollowsThePlainRedirect()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(PlainRedirect), SequenceConnector.Respond("200 OK", "{}"));

        TransferResult result = await PullAsync(connector, TransportSecurityLevel.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsFalse(connector.Targets[1].UseTls);
    }

    private static ValueTask<TransferResult> PullAsync(IConnector connector, TransportSecurityLevel level) =>
        new OciRegistryProtocolHandler(connector)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("oci://reg.example/alpine"), Output = new MemoryStream(), SslLevel = level });
}
