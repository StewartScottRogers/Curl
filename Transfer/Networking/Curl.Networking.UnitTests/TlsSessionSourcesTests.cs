namespace Curl.Networking;

/// <summary>How many finished handshakes <see cref="TlsSessionSources" /> keeps (BL-7326, ADR-1927).</summary>
[TestClass]
public sealed class TlsSessionSourcesTests
{
    [TestMethod]
    public void Remember_ManyClosedConnections_KeepsTheNewest()
    {
        TlsSessionSources sources = new();
        for (int server = 1; server <= 100; server++)
        {
            sources.Remember($"server {server}", Source(isClosed: true));
        }

        Assert.AreEqual(TlsSessionSources.MaximumBeforeClosedAreDropped, Enumerable.Range(1, 100).Count(server => sources.Find($"server {server}") is not null));
        Assert.IsNull(sources.Find("server 75"));
        Assert.IsNotNull(sources.Find("server 76"));
    }

    // An FTP control connection stays open while others come and go, and its data connections resume its session.
    [TestMethod]
    public void Remember_AnOpenConnection_IsKeptHoweverManyFollow()
    {
        TlsSessionSources sources = new();
        TlsSessionSource control = Source(isClosed: false);
        sources.Remember("control", control);
        for (int server = 1; server <= 100; server++)
        {
            sources.Remember($"server {server}", Source(isClosed: true));
        }

        Assert.AreSame(control, sources.Find("control"));
        Assert.IsNull(sources.Find("server 76"));
        Assert.IsNotNull(sources.Find("server 77"));
    }

    [TestMethod]
    public void Remember_TheSameKeyAgain_ReplacesIt()
    {
        TlsSessionSources sources = new();
        sources.Remember("server", Source(isClosed: false));
        TlsSessionSource second = Source(isClosed: false);

        sources.Remember("server", second);

        Assert.AreSame(second, sources.Find("server"));
        Assert.IsNull(sources.Find("another"));
    }

    private static TlsSessionSource Source(bool isClosed)
    {
        MemoryStream stream = new();
        if (isClosed)
        {
            stream.Dispose();
        }

        return new TlsSessionSource(stream, []);
    }
}
