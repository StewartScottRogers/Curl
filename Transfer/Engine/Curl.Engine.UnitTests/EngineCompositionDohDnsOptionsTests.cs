using Curl.Cli;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

/// <summary>
/// Pins that a DoH sub-transfer looks the DoH server's own name up with the transfer's DNS server, interface and
/// local address options, as curl 8.24.0's DoH sub-transfer copies <c>CURLOPT_DNS_SERVERS</c>, <c>DNS_INTERFACE</c>,
/// <c>DNS_LOCAL_IP4</c> and <c>DNS_LOCAL_IP6</c> from the transfer that asked (BL-6823).
/// </summary>
[TestClass]
public sealed class EngineCompositionDohDnsOptionsTests
{
    [TestMethod]
    public async Task CreateDnsResolver_DohUrlWithDnsServers_AsksThoseServersForTheDohServerName()
    {
        RecordingDatagramConnector datagrams = new(CurlExitCode.CouldntResolveHost, "no network");
        CommandLineOptions options = Parse("--dns-servers", "127.0.0.1:5353");

        IDnsResolver resolver = EngineComposition.CreateDnsResolver(EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TlsOf(options), HttpVersion.None, TimeProvider.System, new TcpDialer(), allowsPlainHttpDohUrl: true, dnsDatagramConnector: datagrams);
        _ = await resolver.ResolveAsync("bl6823.example", CancellationToken.None);

        CollectionAssert.Contains(datagrams.Opens, ("127.0.0.1", 5353));
    }

    [TestMethod]
    public void DohServerNameResolverOf_NoDnsOption_IsNullSoTheSystemResolverIsUsed()
    {
        CommandLineOptions options = Parse("-4", "-4");

        Assert.IsNull(EngineComposition.DohServerNameResolverOf(EasyOptionsFromCommandLine.NetworkOf(options), TimeProvider.System, null));
    }

    [TestMethod]
    [DataRow("--dns-servers", "127.0.0.1")]
    [DataRow("--dns-interface", "nosuchif0")]
    [DataRow("--dns-ipv4-addr", "127.0.0.1")]
    [DataRow("--dns-ipv6-addr", "::1")]
    public void DohServerNameResolverOf_EachDnsOption_IsTheDnsServerResolver(string option, string value)
    {
        CommandLineOptions options = Parse(option, value);

        IDnsResolver? resolver = EngineComposition.DohServerNameResolverOf(EasyOptionsFromCommandLine.NetworkOf(options), TimeProvider.System, null);

        Assert.IsInstanceOfType<DnsServerResolver>(resolver);
    }

    [TestMethod]
    public async Task DohServerNameResolverOf_LocalAddressOfTheWrongFamily_ReportsBadConfigurationAsTheOptionsReachedIt()
    {
        CommandLineOptions options = Parse("--dns-ipv4-addr", "::1");
        DnsServerResolver resolver = (DnsServerResolver)EngineComposition.DohServerNameResolverOf(EasyOptionsFromCommandLine.NetworkOf(options), TimeProvider.System, new RecordingDatagramConnector(CurlExitCode.CouldntResolveHost, "none"))!;

        DnsResolution resolution = await resolver.ResolveWithFailureReasonAsync("bl6823.example", CancellationToken.None);

        Assert.AreEqual(DnsLookupFailure.BadConfiguration, resolution.Failure);
    }

    [TestMethod]
    public void DohServerNameResolverOf_WithADatagramConnector_IsTheDnsServerResolver()
    {
        CommandLineOptions options = Parse("--dns-interface", "nosuchif0");

        Assert.IsInstanceOfType<DnsServerResolver>(EngineComposition.DohServerNameResolverOf(EasyOptionsFromCommandLine.NetworkOf(options), TimeProvider.System, new RecordingDatagramConnector(CurlExitCode.CouldntResolveHost, "none")));
    }

    private static CommandLineOptions Parse(string option, string value)
    {
        CommandLineParseResult parsed = CommandLineParser.Parse(["--doh-url", "https://doh.bl6823.example/dns-query", option, value, "http://bl6823.example/"], _ => true, new EmptyPasswordPrompt(), DiskDataFileReader.ForProcess, new DefaultConfigFileSearch(_ => null, isWindows: false, null, null), isWindows: false, _ => null, actsAsQuicBuild: false, actsAsEchBuild: false, actsAsCAresBuild: true);
        Assert.IsTrue(parsed.IsAccepted);
        return parsed.Options;
    }
}
