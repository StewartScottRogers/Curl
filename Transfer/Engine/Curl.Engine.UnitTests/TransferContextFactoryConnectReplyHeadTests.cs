using Curl.Api.Options.Proxy;
using Curl.Cli;
using Curl.Console;
using Curl.Core;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins when <see cref="TransferContextFactory" /> gives a transfer events that write each CONNECT
/// reply head to the header output: only through an HTTP or HTTPS proxy, with a header output, and
/// without <c>--suppress-connect-headers</c> (AF-0298).
/// </summary>
[TestClass]
public sealed class TransferContextFactoryConnectReplyHeadTests
{
    private const string Url = "https://example.com/";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Create_HttpProxyWithHeaderOutput_WritesConnectReplyHeads()
    {
        using MemoryStream headerOutput = new();

        bool writesHeads = WritesConnectReplyHeads([Url], new ProxyEndpoint(ProxyKind.Http, "proxy", 3128, null), headerOutput);

        Diagnostics.Assert("events write CONNECT reply heads", true, writesHeads);
        Assert.IsTrue(writesHeads);
    }

    [TestMethod]
    public void Create_HttpProxyWithoutHeaderOutput_LeavesTheEventsAsTheyAre()
    {
        bool writesHeads = WritesConnectReplyHeads([Url], new ProxyEndpoint(ProxyKind.Http, "proxy", 3128, null), null);

        Diagnostics.Assert("events write CONNECT reply heads", false, writesHeads);
        Assert.IsFalse(writesHeads);
    }

    [TestMethod]
    public void Create_SuppressConnectHeaders_LeavesTheEventsAsTheyAre()
    {
        using MemoryStream headerOutput = new();

        bool writesHeads = WritesConnectReplyHeads(["--suppress-connect-headers", Url], new ProxyEndpoint(ProxyKind.Http, "proxy", 3128, null), headerOutput);

        Diagnostics.Assert("events write CONNECT reply heads", false, writesHeads);
        Assert.IsFalse(writesHeads);
    }

    [TestMethod]
    public void Create_SocksProxyWithHeaderOutput_LeavesTheEventsAsTheyAre()
    {
        using MemoryStream headerOutput = new();

        bool writesHeads = WritesConnectReplyHeads([Url], new ProxyEndpoint(ProxyKind.Socks5, "proxy", 1080, null), headerOutput);

        Diagnostics.Assert("events write CONNECT reply heads", false, writesHeads);
        Assert.IsFalse(writesHeads);
    }

    [TestMethod]
    [DataRow("https://example.com/", true)]
    [DataRow("http://example.com/", true)]
    [DataRow("telnet://example.com/", false)]
    [DataRow("gopher://example.com/", false)]
    [DataRow("dict://example.com/d:x", false)]
    [DataRow("ftp://example.com/", false)]
    public void Create_IncludeWithoutDumpOutput_WritesConnectReplyHeadsOnlyForHttpUrls(string url, bool expected)
    {
        Diagnostics.Arrange("url", url);

        bool writesHeads = WritesConnectReplyHeads(["--include", url], new ProxyEndpoint(ProxyKind.Http, "proxy", 3128, null), null, url);

        Diagnostics.Assert("events write CONNECT reply heads", expected, writesHeads);
        Assert.AreEqual(expected, writesHeads);
    }

    [TestMethod]
    public void Create_IncludeWithDumpOutputOnATelnetUrl_WritesConnectReplyHeadsToTheDumpOutputOnly()
    {
        using MemoryStream headerOutput = new();

        bool writesHeads = WritesConnectReplyHeads(["--include", "telnet://example.com/"], new ProxyEndpoint(ProxyKind.Http, "proxy", 3128, null), headerOutput, "telnet://example.com/");

        Diagnostics.Assert("events write CONNECT reply heads", true, writesHeads);
        Assert.IsTrue(writesHeads);
    }

    [TestMethod]
    [DataRow("https://example.com/", true)]
    [DataRow("http://example.com/", true)]
    [DataRow("rtsp://example.com/", true)]
    [DataRow("file:///dir/x", true)]
    [DataRow("imap://example.com/", false)]
    [DataRow("ftp://example.com/", false)]
    public void Create_Include_MarksTheHeaderLinesCurlsHeaderCallbackWrites(string url, bool expected)
    {
        using MemoryStream output = new();

        TransferContext context = ContextOf(["--include", url], null, null, url, output);

        Assert.AreEqual(expected, context.HeaderOutput is IncludedHeaderLineStream);
        Assert.AreEqual(!expected, ReferenceEquals(output, context.HeaderOutput));
    }

    private static bool WritesConnectReplyHeads(string[] arguments, ProxyEndpoint proxy, Stream? headerOutput, string url = Url)
    {
        using MemoryStream output = new();
        IConnectReplyHeadWritingEvents.PassOnAsync(ContextOf(arguments, proxy, headerOutput, url, output).Events, "HTTP/1.1 200 OK\r\n\r\n"u8.ToArray(), CancellationToken.None).GetAwaiter().GetResult();
        return output.Length > 0 || headerOutput is { Length: > 0 };
    }

    internal static TransferContext ContextOf(string[] arguments, ProxyEndpoint? proxy, Stream? headerOutput, string url, Stream output)
    {
        using MemoryStream standardInput = new();
        CommandLineOptions options = CommandLineParser.Parse(arguments, _ => true).Options!;

        return new TransferContextFactory(standardInput)
            .Create(EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.HttpOf(options), EasyOptionsFromCommandLine.BehaviourOf(options), EasyOptionsFromCommandLine.TransferOf(options), EasyOptionsFromCommandLine.ProtocolOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), EasyOptionsFromCommandLine.NetworkOf(options), CurlUrl.Parse(url), output, null, null, headerOutput, proxy: proxy);
    }
}
