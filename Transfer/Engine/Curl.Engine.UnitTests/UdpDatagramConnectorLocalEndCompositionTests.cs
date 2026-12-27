using Curl.Api.Options.Network;
using Curl.Networking;

namespace Curl.Engine;

/// <summary>The run's UDP connector takes <c>--interface</c>, <c>--local-port</c> and <c>--unix-socket</c> (EXT-309).</summary>
[TestClass]
public sealed class UdpDatagramConnectorLocalEndCompositionTests
{
    [TestMethod]
    public void CreateUdpDatagramConnector_LocalPortAndUnixSocket_GivesThemToTheConnector()
    {
        EasyNetworkOptions network = new() { Url = "tftp://h/a", LocalPort = 25900, UnixSocketPath = "/tmp/s" };

        UdpDatagramConnector connector = EngineComposition.CreateUdpDatagramConnector(network, new SystemDnsResolver(), TimeProvider.System);

        Assert.AreEqual(25900, connector.LocalBinding!.FirstPort);
        Assert.AreEqual("/tmp/s", connector.UnixSocket!.Path);
    }
}
