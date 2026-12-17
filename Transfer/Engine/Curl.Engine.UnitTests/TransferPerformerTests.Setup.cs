using System.Text;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Protocols;
using Curl.Cli;
using Curl.Console;
using Curl.Core;
using Curl.Core.Hsts;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins the per-transfer setup split into <see cref="TransferPerformer" /> (ADR-0506, BL-2283): a
/// rejected URL, the proxy <c>-x</c> chooses, a missing known-hosts file, the HSTS upgrade of an
/// <c>http://</c> URL and the <c>-b</c> file loaded before the request, on fakes.
/// </summary>
public sealed partial class TransferPerformerTests
{
    private readonly TransferPerformer sshPerformer = new(TimeProvider.System, EasyErrorText);

    [TestMethod]
    public void ReportUrlRejected_UnparsableHost_Exits3AndReportsTheRejection()
    {
        CommandLineOptions options = Parse("http://exa mple.com/");
        InfoRecordingEvents events = new();

        bool parsed = TransferPerformer.TryParseTransferUrl("http://exa mple.com/", options.DisallowUsernameInUrl, options.PathAsIs, out _, out CurlUrlRejection rejection);
        TransferResult result = TransferPerformer.ReportUrlRejected(rejection, events);

        Assert.IsFalse(parsed);
        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(TransferPerformer.UrlRejectedPrefix + rejection.ToCurlMessage(), result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { result.ErrorMessage }, events.Info);
    }

    [TestMethod]
    public void ReportUrlRejected_UserUnderDisallowUsernameInUrl_Exits67()
    {
        CommandLineOptions options = Parse("--disallow-username-in-url", "http://user@example.com/");

        bool parsed = TransferPerformer.TryParseTransferUrl("http://user@example.com/", options.DisallowUsernameInUrl, options.PathAsIs, out _, out CurlUrlRejection rejection);
        TransferResult result = TransferPerformer.ReportUrlRejected(rejection, new InfoRecordingEvents());

        Assert.IsFalse(parsed);
        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
    }

    [TestMethod]
    public void ParsedUrlRefusal_HostLongerThanTheMaximum_Exits3()
    {
        CurlUrl url = CurlUrl.Parse("http://" + new string('a', TransferPerformer.MaximumHostLength + 1) + "/");

        TransferResult? refusal = TransferPerformer.ParsedUrlRefusal(url);

        Assert.AreEqual(CurlExitCode.UrlMalformat, refusal!.ExitCode);
        Assert.AreEqual(TransferPerformer.TooLongHostnameMessage, refusal.ErrorMessage);
        Assert.IsNull(TransferPerformer.ParsedUrlRefusal(CurlUrl.Parse(First)));
    }

    [TestMethod]
    public void ParsedUrlRefusal_HostOfExactlyTheMaximum_IsNotRefused()
    {
        CurlUrl url = CurlUrl.Parse("http://" + new string('a', TransferPerformer.MaximumHostLength) + "/");

        Assert.IsNull(TransferPerformer.ParsedUrlRefusal(url));
    }

    [TestMethod]
    public void TrySelectProxyAndCredentials_ProxyOption_ChoosesThatProxy()
    {
        CommandLineOptions options = Parse("-x", "http://proxy.example:3128", First);
        EngineTransferState state = NewState();

        bool selected = TransferPerformer.TrySelectProxyAndCredentials(
            HttpDispatch(), EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), CurlUrl.Parse(First), state, new InfoRecordingEvents(), NoDiagnosticLog.Instance, CredentialLookup(),
            out ProxyEndpoint? proxy, out TransferResult? failure);

        Assert.IsTrue(selected);
        Assert.IsNull(failure);
        Assert.AreEqual("proxy.example", proxy!.Host);
        Assert.AreEqual(3128, proxy.Port);
    }

    [TestMethod]
    public void TrySelectProxyAndCredentials_ProxySelectionRefused_ReturnsFalseWithTheRefusal()
    {
        CommandLineOptions options = Parse("--preproxy", "http://pre.example:8080", "-x", "http://proxy.example:3128", First);

        bool selected = TransferPerformer.TrySelectProxyAndCredentials(
            HttpDispatch(), EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), CurlUrl.Parse(First), NewState(), new InfoRecordingEvents(), NoDiagnosticLog.Instance, CredentialLookup(),
            out _, out TransferResult? failure);

        Assert.IsFalse(selected);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, failure!.ExitCode);
    }

    [TestMethod]
    public void TrySelectProxyAndCredentials_SchemeNoHandlerServes_Exits1AndReportsIt()
    {
        CommandLineOptions options = Parse("gopher://example.com/");
        InfoRecordingEvents events = new();

        bool selected = TransferPerformer.TrySelectProxyAndCredentials(
            HttpDispatch(), EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), CurlUrl.Parse("gopher://example.com/"), NewState(), events, NoDiagnosticLog.Instance, CredentialLookup(),
            out _, out TransferResult? failure);

        Assert.IsFalse(selected);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, failure!.ExitCode);
        CollectionAssert.AreEqual(new[] { "Protocol \"gopher\" not supported" }, events.Info);
    }

    [TestMethod]
    public void ResolveSshOptions_NoKnownHostsFileFound_UsesTheDefaultPathAndGoesOn()
    {
        List<string?> recorded = [];
        EngineTransferState state = NewState();

        TransferPerformer.ResolveSshOptions(
            EasyOptionsFromCommandLine.TransferSettingsOf(Parse(SftpUrl)), new EasySshOptions(), CurlUrl.Parse(SftpUrl), state, () => "/.ssh/known_hosts", recorded.Add);

        CollectionAssert.AreEqual(new[] { "/.ssh/known_hosts" }, recorded);
        Assert.AreEqual("/.ssh/known_hosts", state.Ssh!.KnownHostsPath);
    }

    [TestMethod]
    public void ResolveSshOptions_KnownHostsOptionGiven_UsesItWithoutSearching()
    {
        List<string?> recorded = [];
        EngineTransferState state = NewState();

        TransferPerformer.ResolveSshOptions(
            EasyOptionsFromCommandLine.TransferSettingsOf(Parse(SftpUrl)), new EasySshOptions { KnownHostsFile = "given" }, CurlUrl.Parse(SftpUrl), state, () => throw new AssertFailedException("searched"), recorded.Add);

        CollectionAssert.AreEqual(new[] { "given" }, recorded);
        Assert.AreEqual("given", state.Ssh!.KnownHostsPath);
    }

    [TestMethod]
    public void ResolveSshOptions_InsecureGiven_UsesNoKnownHostsFileWithoutSearching()
    {
        List<string?> recorded = [];
        EngineTransferState state = NewState();

        TransferPerformer.ResolveSshOptions(
            EasyOptionsFromCommandLine.TransferSettingsOf(Parse("-k", SftpUrl)), new EasySshOptions { KnownHostsFile = "given" }, CurlUrl.Parse(SftpUrl), state, () => throw new AssertFailedException("searched"), recorded.Add);

        CollectionAssert.AreEqual(new string?[] { null }, recorded);
        Assert.IsNull(state.Ssh!.KnownHostsPath);
    }

    [TestMethod]
    public void ResolveSshOptions_HttpUrl_LeavesTheTransferWithoutSshOptions()
    {
        EngineTransferState state = NewState();

        TransferPerformer.ResolveSshOptions(
            EasyOptionsFromCommandLine.TransferSettingsOf(Parse(First)), new EasySshOptions(), CurlUrl.Parse(First), state, () => throw new AssertFailedException("searched"), _ => throw new AssertFailedException("recorded"));

        Assert.IsNull(state.Ssh);
    }

    [TestMethod]
    public async Task SwitchToHttpsForHstsAsync_HttpUrlOfAKnownHost_SwitchesToHttpsAndReportsIt()
    {
        HstsTransferPolicy hsts = new(clock);
        hsts.StoreFromResponse(CurlUrl.Parse("https://example.com/"), "max-age=31536000", clock.GetUtcNow());
        InfoRecordingEvents events = new();

        string url = await TransferPerformer.SwitchToHttpsForHstsAsync(hsts, SettingsOf("http://example.com/a"), NetworkOf("http://example.com/a"), new EasyHttpOptions(), "http://example.com/a", new ReadRecordingFileSystem(), events);

        Assert.AreEqual("https://example.com/a", url);
        CollectionAssert.AreEqual(new[] { HstsTransferPolicy.SwitchedMessagePrefix + "https://example.com/a" }, events.Info);
    }

    [TestMethod]
    public async Task SwitchToHttpsForHstsAsync_UnknownHost_KeepsTheUrl()
    {
        InfoRecordingEvents events = new();

        string url = await TransferPerformer.SwitchToHttpsForHstsAsync(new HstsTransferPolicy(clock), SettingsOf(First), NetworkOf(First), new EasyHttpOptions(), First, new ReadRecordingFileSystem(), events);

        Assert.AreEqual(First, url);
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    public async Task SwitchToHttpsForHstsAsync_HstsFileNamingTheHost_ReadsItAndSwitches()
    {
        ReadRecordingFileSystem fileSystem = new();
        fileSystem.ExistingContent["hsts.txt"] = Encoding.ASCII.GetBytes("example.com \"20991231 00:00:00\"\n");
        InfoRecordingEvents events = new();

        string url = await TransferPerformer.SwitchToHttpsForHstsAsync(
            new HstsTransferPolicy(clock), SettingsOf("http://example.com/a"), NetworkOf("http://example.com/a"), new EasyHttpOptions { Hsts = "hsts.txt" }, "http://example.com/a", fileSystem, events);

        CollectionAssert.AreEqual(new[] { "hsts.txt" }, fileSystem.ReadPaths);
        Assert.AreEqual("https://example.com/a", url);
    }

    [TestMethod]
    public async Task LoadCookieFilesAsync_CookieFileBeforeAnHttpRequest_LoadsItsCookies()
    {
        CommandLineOptions options = Parse("-b", "cookies.txt", "http://example.com/");
        CookieEngine cookies = CookieEngine.FromHttpOptions(EasyOptionsFromCommandLine.HttpOf(options))!;
        ReadRecordingFileSystem fileSystem = new();
        fileSystem.ExistingContent["cookies.txt"] = Encoding.ASCII.GetBytes("example.com\tFALSE\t/\tFALSE\t0\tname\tvalue\n");
        InfoRecordingEvents events = new();

        await new TransferPerformer(clock, EasyErrorText).LoadCookieFilesAsync(cookies, EasyOptionsFromCommandLine.TransferSettingsOf(options), "http://example.com/", fileSystem, Stream.Null, events);

        Assert.AreEqual("name=value", cookies.HandlerStore.GetCookieHeader(CurlUrl.Parse("http://example.com/"), false, clock.GetUtcNow(), events));
    }

    [TestMethod]
    public async Task LoadCookieFilesAsync_FileUrl_ReadsNoCookieFile()
    {
        CommandLineOptions options = Parse("-b", "cookies.txt", "file:///dir/x");
        ReadRecordingFileSystem fileSystem = new();

        await new TransferPerformer(clock, EasyErrorText).LoadCookieFilesAsync(
            CookieEngine.FromHttpOptions(EasyOptionsFromCommandLine.HttpOf(options)), EasyOptionsFromCommandLine.TransferSettingsOf(options), "file:///dir/x", fileSystem, Stream.Null, new InfoRecordingEvents());

        Assert.IsEmpty(fileSystem.ReadPaths);
    }

    [TestMethod]
    [DataRow(null, "http://example.com/a", false)]
    [DataRow("alt.txt", "http://example.com/a", true)]
    [DataRow("alt.txt", "ftp://example.com/a", false)]
    public async Task OpenAltSvcCacheAsync_OptionAndUrl_OpensACacheOnlyForAltSvcOptionAndHttpUrl(string? altSvcFile, string url, bool opens)
    {
        EngineTransferState state = new();

        await sshPerformer.OpenAltSvcCacheAsync(
            state, SettingsOf(url), NetworkOf(url), new EasyHttpOptions { AltSvc = altSvcFile }, url, new ReadRecordingFileSystem(), new SilentDiagnosticLog(), false);

        Assert.AreEqual(opens, state.AltSvc is not null);
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public async Task OpenAltSvcCacheAsync_GivenAClock_CountsExpiryOnItNotOnThePerformersClock(bool givesClock, bool expectsRoute)
    {
        MovableUtcClock altSvcClock = new();
        EngineTransferState state = new();
        string url = "https://h.test/";

        await sshPerformer.OpenAltSvcCacheAsync(
            state, SettingsOf(url), NetworkOf(url), new EasyHttpOptions { AltSvc = string.Empty, HttpVersion = HttpVersion.Http2 }, url, new ReadRecordingFileSystem(), new SilentDiagnosticLog(), false, givesClock ? altSvcClock : null);
        AltSvcTransferCache cache = state.AltSvc!;
        cache.StoreFromResponse(CurlUrl.Parse(url), "h2=\":8443\"", System.Net.HttpVersion.Version11, DateTimeOffset.UtcNow);
        altSvcClock.Now += TimeSpan.FromDays(2);

        Assert.AreEqual(expectsRoute, cache.ApplyTo(CurlUrl.Parse(url), new Curl.Protocol.Abstractions.HttpRequestOptions()).AltSvcRoute is not null);
    }
    private sealed class MovableUtcClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private const string SftpUrl = "sftp://example.com/file";

    private sealed class SilentDiagnosticLog : IDiagnosticLog
    {
        public bool IsEnabled(DiagnosticLogLevel level) => false;

        public void Write(DiagnosticLogLevel level, string component, string message)
        {
        }
    }

    private static CommandLineOptions Parse(params string[] arguments) => CommandLineParser.Parse(arguments, _ => true).Options!;

    private static EngineTransferSettings SettingsOf(string url) => EasyOptionsFromCommandLine.TransferSettingsOf(Parse(url));

    private static EasyNetworkOptions NetworkOf(string url) => EasyOptionsFromCommandLine.NetworkOf(Parse(url));

    private static TransferDispatch HttpDispatch() => new(new ProtocolDispatcher([new ScriptedHandler()]));

    private static TransferCredentialLookup CredentialLookup() => new(_ => null, _ => null, runsOnWindows: false);

    /// <summary>Records the info lines; drops the rest.</summary>
    private sealed class InfoRecordingEvents : ITransferEvents
    {
        public List<string> Info { get; } = [];

        public void ReportInfo(string text) => Info.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportTlsMessage(TlsMessageEvent message)
        {
        }

        public void ReportTlsTrust(TlsTrustEvent trust)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }

    /// <summary>Opens the files it was given for reading, records every path it was asked to read, and writes nothing.</summary>
    private sealed class ReadRecordingFileSystem : IFileSystem
    {
        public Dictionary<string, byte[]> ExistingContent { get; } = [];

        public List<string> ReadPaths { get; } = [];

        public ValueTask<FileOpenResult> OpenForReadAsync(string path, CancellationToken cancellationToken)
        {
            ReadPaths.Add(path);
            return ValueTask.FromResult(ExistingContent.TryGetValue(path, out byte[]? content)
                ? FileOpenResult.Opened(new MemoryStream(content, writable: false), content.Length, null)
                : FileOpenResult.Failed(FileAccessStatus.NotFound));
        }

        public ValueTask<FileOpenResult> OpenForWriteAsync(string path, FileWriteMode mode, UnixFileMode createMode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
