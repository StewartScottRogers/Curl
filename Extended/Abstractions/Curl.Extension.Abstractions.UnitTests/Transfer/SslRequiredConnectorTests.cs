using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>Tests <see cref="SslRequiredConnector"/> (ADR-1752).</summary>
[TestClass]
public sealed class SslRequiredConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_SslRequiredWithoutTls_FailsWithExit64WithoutConnecting()
    {
        RecordingConnector inner = new();

        ConnectResult result = await ConnectorOver(inner, TransportSecurityLevel.Required)
            .ConnectAsync(new ConnectTarget("host", 80, false), CancellationToken.None);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, "Requested SSL level failed: host:80 is not TLS, which --ssl-reqd requires"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsNull(inner.Target);
    }

    [TestMethod]
    [DataRow(TransportSecurityLevel.Required, true)]
    [DataRow(TransportSecurityLevel.Try, false)]
    [DataRow(TransportSecurityLevel.None, false)]
    public async Task ConnectAsync_TlsOrNotRequired_PassesTheTargetOn(TransportSecurityLevel level, bool useTls)
    {
        RecordingConnector inner = new();
        ConnectTarget target = new("host", 80, useTls);

        ConnectResult result = await ConnectorOver(inner, level).ConnectAsync(target, CancellationToken.None);

        Assert.AreSame(target, inner.Target);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_WithoutATarget_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            async () => await ConnectorOver(new RecordingConnector(), TransportSecurityLevel.None).ConnectAsync(null!, CancellationToken.None));

    private static SslRequiredConnector ConnectorOver(IConnector inner, TransportSecurityLevel level) =>
        new(inner, new TransferContext { Url = CurlUrl.Parse("s3://host/"), Output = new MemoryStream(), SslLevel = level });

    private sealed class RecordingConnector : IConnector
    {
        public ConnectTarget? Target { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Target = target;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "recorded"));
        }
    }
}
