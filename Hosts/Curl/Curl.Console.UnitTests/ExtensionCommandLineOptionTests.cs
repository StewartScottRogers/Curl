using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins an extension's command-line option end to end through the runner (ADR-1006): parsed into its option
/// group and read back as the group's <see cref="ExtensionOptionValues"/>, and refused as curl refuses an
/// unknown option under <c>CURL_EXTENSIONS=0</c>.
/// </summary>
[TestClass]
public sealed class ExtensionCommandLineOptionTests
{
    private static readonly ExtensionOption CacheDirectory = new("test-cache-dir", ExtensionOptionArgument.Value, "Test cache directory");
    private static readonly ExtensionOption Flag = new("test-flag", ExtensionOptionArgument.None, "Test flag");
    private static readonly ExtensionOption NotGiven = new("test-not-given", ExtensionOptionArgument.None, "Test option not given");

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem fileSystem = new();
    private readonly RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");
    private ExtensionOptionValues? transferValues;

    [TestMethod]
    public async Task RunAsync_ExtensionOptions_ReachTheTransferAsTheGroupsValues()
    {
        int exitCode = await RunAsync(["--test-cache-dir", "dir", "--test-flag", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(0, standardError.Length);
        Assert.IsNotNull(transferValues);
        Assert.AreEqual("dir", transferValues.ValueOf(CacheDirectory));
        Assert.AreEqual(string.Empty, transferValues.ValueOf(Flag));
        Assert.IsFalse(transferValues.IsGiven(NotGiven));
        Assert.HasCount(1, file.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_CacertCapathInsecureAndSslNoRevoke_ReachTheExtensionsAsTheTransfersTlsTrust()
    {
        string caFile = typeof(ExtensionCommandLineOptionTests).Assembly.Location;
        int exitCode = await RunAsync(["--cacert", caFile, "--capath", "cadir", "-k", "--ssl-no-revoke", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(new ExtensionTlsTrust(true, caFile, "cadir", SkipRevocationCheck: true), transferValues!.TlsTrust);
    }

    [TestMethod]
    public async Task RunAsync_KnownhostsAndHostpubsha256_ReachTheExtensionsAsTheTransfersSshTrust()
    {
        string knownHosts = typeof(ExtensionCommandLineOptionTests).Assembly.Location;
        int exitCode = await RunAsync(["--knownhosts", knownHosts, "--hostpubsha256", "pin", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(new ExtensionSshTrust(knownHosts, "pin"), transferValues!.SshTrust);
    }

    [TestMethod]
    public async Task RunAsync_PinnedPublicKeysAndProxyTrust_ReachTheExtensionsAsTheTransfersTlsTrust()
    {
        string caFile = typeof(ExtensionCommandLineOptionTests).Assembly.Location;
        int exitCode = await RunAsync(["--pinnedpubkey", "sha256//AAAA", "--proxy-insecure", "--proxy-cacert", caFile, "--proxy-capath", "pdir", "--proxy-pinnedpubkey", "sha256//BBBB", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(new ExtensionTlsTrust(PinnedPublicKey: "sha256//AAAA", ProxyInsecure: true, ProxyCaCertificateFile: caFile, ProxyCaCertificateDirectory: "pdir", ProxyPinnedPublicKey: "sha256//BBBB"), transferValues!.TlsTrust);
    }

    [TestMethod]
    public async Task RunAsync_TheRevocationOptions_ReachTheExtensionsAsTheTransfersTlsTrust_Adr2060()
    {
        string listFile = typeof(ExtensionCommandLineOptionTests).Assembly.Location;
        int exitCode = await RunAsync(["--ssl-revoke-best-effort", "--cert-status", "--crlfile", listFile, "--proxy-crlfile", listFile, "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(
            new ExtensionTlsTrust(RevocationCheckBestEffort: true, RequiresCertificateStatus: true, CertificateRevocationListFile: listFile, ProxyCertificateRevocationListFile: listFile),
            transferValues!.TlsTrust);
    }

    [TestMethod]
    public async Task RunAsync_CertAndProxyCert_ReachTheExtensionsAsTheTransfersClientCertificatesWithoutPassPhrases()
    {
        int exitCode = await RunAsync(["--cert", "c.pem:secret", "--cert-type", "PEM", "--key", "k.key", "--proxy-cert", "p.p12:other", "--proxy-cert-type", "P12", "--proxy-key", "pk.key", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(new ExtensionClientCertificates("c.pem", "PEM", "k.key", "p.p12", "P12", "pk.key"), transferValues!.ClientCertificates);
    }

    [TestMethod]
    public async Task RunAsync_ResolveAndConnectTo_ReachTheExtensionsAsTheTransfersConnectionOverrides()
    {
        int exitCode = await RunAsync(["--resolve", "a.test:443:127.0.0.1", "--resolve", "b.test:80:127.0.0.2", "--connect-to", "c.test:443:d.test:8443", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "a.test:443:127.0.0.1", "b.test:80:127.0.0.2" }, transferValues!.ConnectionOverrides.ResolveEntries.ToArray());
        CollectionAssert.AreEqual(new[] { "c.test:443:d.test:8443" }, transferValues.ConnectionOverrides.ConnectToMappings.ToArray());
        Assert.IsNull(transferValues.ConnectionOverrides.PreProxy);
    }

    [TestMethod]
    [DataRow("--unix-socket", "unix-socket")]
    [DataRow("--abstract-unix-socket", "abstract-unix-socket")]
    public async Task RunAsync_TheOptionsChoosingTheServer_ReachTheExtensionsAsRoutingOptions_Adr2002(string option, string name)
    {
        int exitCode = await RunAsync([option, "/run/a.sock", "--doh-url", "https://doh.test/q", "--haproxy-clientip", "192.0.2.9", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { name + "=/run/a.sock", "doh-url=https://doh.test/q", "haproxy-clientip=192.0.2.9" }, transferValues!.ConnectionOverrides.RoutingOptions.ToArray());
    }
    [TestMethod]
    public async Task RunAsync_PreProxy_ReachesTheExtensionsAsTheTransfersConnectionOverrides()
    {
        int exitCode = await RunAsync(["--preproxy", "socks5://192.0.2.7:1080", "file:///x"], _ => null);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("socks5://192.0.2.7:1080", transferValues!.ConnectionOverrides.PreProxy);
    }

    [TestMethod]
    public async Task RunAsync_ExtensionOptionWithExtensionsOff_IsRefusedAsAnUnknownOption()
    {
        int exitCode = await RunAsync(["--test-flag", "file:///x"], name => name == "CURL_EXTENSIONS" ? "0" : null);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(
            "curl: option --test-flag: is unknown" + Environment.NewLine
            + "curl: try 'curl --help' or 'curl --manual' for more information" + Environment.NewLine,
            Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual(0, standardOutput.Length);
        Assert.IsNull(transferValues);
        Assert.IsEmpty(file.Contexts);
    }

    private Task<int> RunAsync(IReadOnlyList<string> arguments, Func<string, string?> environment) =>
        new CurlCommandRunner(
                CreateTransferDispatch,
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                terminalColumns: TerminalColumns.Default,
                readEnvironmentVariable: environment,
                extensionOptions: [CacheDirectory, Flag, NotGiven])
            .RunAsync(arguments);

    private TransferDispatch CreateTransferDispatch(CommandLineOptions options)
    {
        transferValues = CurlComposition.ExtensionOptionValuesOf(options);
        return new TransferDispatch(new ProtocolDispatcher([file]));
    }
}
