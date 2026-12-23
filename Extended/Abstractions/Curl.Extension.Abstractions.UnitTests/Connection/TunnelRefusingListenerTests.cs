using System.Net;

namespace Curl.Extension.Abstractions.Connection;

/// <summary>Pins ADR-1829 (BL-7240): under a tunnel, FTP's active mode gets a listener that binds nothing and names both options.</summary>
[TestClass]
public sealed class TunnelRefusingListenerTests
{
    private const string Message = "--example-tunnel cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel";

    private static readonly ExtensionOption Tunnel = new("example-tunnel", ExtensionOptionArgument.None, "Connect through a tunnel");

    [TestMethod]
    public async Task FtpListenerOver_ATunnel_GivesAListenerThatRefusesBeforeAndWhenAsked()
    {
        CurlListener curl = new();
        IConnectionListener listener = ConnectionHooks.ActivatedBy(ExtensionOptionValues.None, [_ => new Hook(reachesOneEndpointOnly: false)]).FtpListenerOver(curl);

        ListenResult asked = await listener.ListenAsync(new ListenTarget(IPAddress.Loopback, 0, 0), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.FtpPortFailed, listener.RefusalBeforeListening!.ExitCode);
        Assert.AreEqual(Message, listener.RefusalBeforeListening.ErrorMessage);
        Assert.IsNull(asked.PendingConnection);
        Assert.AreEqual(Message, asked.ErrorMessage);
    }

    [TestMethod]
    public void FtpListenerOver_WithoutATunnel_GivesCurlsListener()
    {
        IConnectionListener curl = new CurlListener();

        Assert.AreSame(curl, ConnectionHooks.None.FtpListenerOver(curl));
        Assert.AreSame(curl, ConnectionHooks.ActivatedBy(ExtensionOptionValues.None, [_ => new Hook(reachesOneEndpointOnly: true)]).FtpListenerOver(curl));
        Assert.IsNull(curl.RefusalBeforeListening);
    }

    private sealed class Hook(bool reachesOneEndpointOnly) : IConnectionHook
    {
        public ExtensionOption Option => Tunnel;

        public bool ReachesOneEndpointOnly => reachesOneEndpointOnly;

        public IConnector ConnectorOver(IConnector curlConnector) => curlConnector;
    }

    private sealed class CurlListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never listens");
    }
}
