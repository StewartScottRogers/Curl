using System.Text;
using Curl.Kerberos;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="HandBuiltKerberosSources" />: <c>krb5.conf</c> and the default credential
/// cache found where MIT finds them, through an in-memory file reader, and the ticket source
/// and KDC client made over them, whose <c>https://</c> KDCs go through the proxy transport.
/// </summary>
[TestClass]
public sealed class HandBuiltKerberosSourcesTests
{
    private const string Realm = "EXAMPLE.TEST";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void ReadConfiguration_Krb5ConfigSet_ReadsThatFile()
    {
        MemoryFiles files = new() { ["/etc/other.conf"] = "[libdefaults]\n default_realm = EXAMPLE.TEST\n" };
        Diagnostics.Arrange("KRB5_CONFIG", "/etc/other.conf");

        KerberosConfiguration configuration = Sources(files, name => name == "KRB5_CONFIG" ? "/etc/other.conf" : null).ReadConfiguration();
        Diagnostics.Act("default realm", configuration.DefaultRealm);

        Diagnostics.Assert("default realm", "EXAMPLE.TEST", configuration.DefaultRealm);
        Assert.AreEqual("EXAMPLE.TEST", configuration.DefaultRealm);
    }

    [TestMethod]
    public void CreateCredentialCacheStore_NoKrb5ccname_ReadsTmpKrb5ccOfTheUserId()
    {
        MemoryFiles files = new();
        Diagnostics.Arrange("files", "none; no KRB5CCNAME; user id 1000");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Sources(files, _ => null).CreateCredentialCacheStore().ReadDefault());
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("paths read", string.Join("|", files.PathsRead));

        Diagnostics.Assert("failure error", KerberosFileError.NotFound, failure.Error);
        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
        Diagnostics.Assert("paths read", "/etc/krb5.conf|/tmp/krb5cc_1000", string.Join("|", files.PathsRead));
        CollectionAssert.AreEqual(new[] { "/etc/krb5.conf", "/tmp/krb5cc_1000" }, files.PathsRead);
    }

    [TestMethod]
    public async Task CreateTicketSource_NoCache_FailsBeforeAnyKdcExchange()
    {
        MemoryFiles files = new();
        Authentication.KerberosServiceTicketSource source = Sources(files, _ => null).CreateTicketSource();
        Diagnostics.Arrange("service", "HTTP/server.example.test");

        KerberosFileException failure = await Assert.ThrowsExactlyAsync<KerberosFileException>(() => source.GetAsync("HTTP", "server.example.test", CancellationToken.None));
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("paths read", string.Join("|", files.PathsRead));

        Diagnostics.Assert("paths read", "/etc/krb5.conf|/etc/krb5.conf|/tmp/krb5cc_1000", string.Join("|", files.PathsRead));
        CollectionAssert.AreEqual(new[] { "/etc/krb5.conf", "/etc/krb5.conf", "/tmp/krb5cc_1000" }, files.PathsRead);
    }

    [TestMethod]
    public void CreateCredentialCacheStore_DefaultCcacheNameNamesAKeyringCache_SearchesTheGivenKeyring()
    {
        MemoryFiles files = new() { ["/etc/krb5.conf"] = "[libdefaults]\n default_ccache_name = KEYRING:session:r2k\n" };
        RecordingKeyring keyring = new();
        HandBuiltKerberosSources sources = new(files, new NoFileWriter(), _ => null, () => 1000, new NoSrvRecords(), new UnreachableKdc(), new RecordingProxy(), TimeProvider.System, keyring: keyring);
        Diagnostics.Arrange("default_ccache_name", "KEYRING:session:r2k");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => sources.CreateCredentialCacheStore().ReadDefault());
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("searched", string.Join("|", keyring.Searched));

        Diagnostics.Assert("failure error", KerberosFileError.NotFound, failure.Error);
        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
        Diagnostics.Assert("first search", "-3/keyring/_krb_r2k", keyring.Searched[0]);
        Assert.AreEqual("-3/keyring/_krb_r2k", keyring.Searched[0]);
    }

    [TestMethod]
    public void CreateCredentialCacheStore_Krb5ccnameNamesAKcmCache_ConnectsThroughTheGivenConnector()
    {
        RecordingKcm kcm = new();
        HandBuiltKerberosSources sources = new(new MemoryFiles(), new NoFileWriter(), name => name == "KRB5CCNAME" ? "KCM:" : null, () => 1000, new NoSrvRecords(), new UnreachableKdc(), new RecordingProxy(), TimeProvider.System, kcm);
        Diagnostics.Arrange("KRB5CCNAME", "KCM:");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => sources.CreateCredentialCacheStore().ReadDefault());
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("socket paths", string.Join("|", kcm.SocketPaths));

        Diagnostics.Assert("failure error", KerberosFileError.KcmNotRunning, failure.Error);
        Assert.AreEqual(KerberosFileError.KcmNotRunning, failure.Error);
        Diagnostics.Assert("socket paths", CredentialCacheStore.DefaultKcmSocketPath, string.Join("|", kcm.SocketPaths));
        CollectionAssert.AreEqual(new[] { CredentialCacheStore.DefaultKcmSocketPath }, kcm.SocketPaths);
    }

    [TestMethod]
    public void ReadProcessEnvironmentVariable_Name_ReadsTheProcessEnvironment()
    {
        Diagnostics.Arrange("variable", "PATH");

        string? actual = HandBuiltKerberosSources.ReadProcessEnvironmentVariable("PATH");
        Diagnostics.Act("value is null", actual is null);

        Diagnostics.Assert("value is null", Environment.GetEnvironmentVariable("PATH") is null, actual is null);
        Assert.AreEqual(Environment.GetEnvironmentVariable("PATH"), HandBuiltKerberosSources.ReadProcessEnvironmentVariable("PATH"));
    }

    [TestMethod]
    public async Task CreateKdcClient_Configuration_MakesAClientThatContactsTheConfiguredKdcThroughTheTransport()
    {
        MemoryFiles files = new() { ["/etc/krb5.conf"] = "[realms]\n EXAMPLE.TEST = {\n kdc = kdc.example.test:750\n }\n" };
        UnreachableKdc transport = new();
        HandBuiltKerberosSources sources = new(files, new NoFileWriter(), _ => null, () => 1000, new NoSrvRecords(), transport, new RecordingProxy(), TimeProvider.System);
        KerberosKdcClient client = sources.CreateKdcClient(sources.ReadConfiguration());
        using CredentialCache cache = new(null, new KerberosPrincipal(1, Realm, ["alice"]), [TicketGrantingTicket()]);
        Diagnostics.Arrange("kdc", "kdc.example.test:750");

        KerberosKdcException failure = await Assert.ThrowsExactlyAsync<KerberosKdcException>(
            () => client.GetServiceTicketAsync(new KerberosPrincipal(3, Realm, ["HTTP", "server.example.test"]), cache, CancellationToken.None));
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("contacted", string.Join("|", transport.Contacted));

        Diagnostics.Assert("failure error", KerberosKdcError.KdcUnreachable, failure.Error);
        Assert.AreEqual(KerberosKdcError.KdcUnreachable, failure.Error);
        Diagnostics.Assert("contacted", "kdc.example.test:750", string.Join("|", transport.Contacted.Distinct()));
        CollectionAssert.AreEqual(new[] { "kdc.example.test:750" }, transport.Contacted.Distinct().ToArray());
    }

    [TestMethod]
    public async Task CreateKdcClient_HttpsKdc_PostsThroughTheProxyTransport()
    {
        MemoryFiles files = new() { ["/etc/krb5.conf"] = "[realms]\n EXAMPLE.TEST = {\n kdc = https://kdcproxy.example.test/KdcProxy\n }\n" };
        RecordingProxy proxy = new();
        HandBuiltKerberosSources sources = new(files, new NoFileWriter(), _ => null, () => 1000, new NoSrvRecords(), new UnreachableKdc(), proxy, TimeProvider.System);
        KerberosKdcClient client = sources.CreateKdcClient(sources.ReadConfiguration());
        using CredentialCache cache = new(null, new KerberosPrincipal(1, Realm, ["alice"]), [TicketGrantingTicket()]);
        Diagnostics.Arrange("kdc", "https://kdcproxy.example.test/KdcProxy");

        KerberosKdcException failure = await Assert.ThrowsExactlyAsync<KerberosKdcException>(
            () => client.GetServiceTicketAsync(new KerberosPrincipal(3, Realm, ["HTTP", "server.example.test"]), cache, CancellationToken.None));
        Diagnostics.Act("failure error", failure.Error);
        Diagnostics.Act("posted", string.Join("|", proxy.Posted));

        Diagnostics.Assert("failure error", KerberosKdcError.KdcUnreachable, failure.Error);
        Assert.AreEqual(KerberosKdcError.KdcUnreachable, failure.Error);
        Diagnostics.Assert("posted", "kdcproxy.example.test:443/KdcProxy", string.Join("|", proxy.Posted));
        Assert.AreEqual("kdcproxy.example.test:443/KdcProxy", proxy.Posted.Single());
    }

    private static HandBuiltKerberosSources Sources(MemoryFiles files, Func<string, string?> environment) =>
        new(files, new NoFileWriter(), environment, () => 1000, new NoSrvRecords(), new UnreachableKdc(), new RecordingProxy(), TimeProvider.System);

    private sealed class MemoryFiles : Dictionary<string, string>, IKerberosFileReader
    {
        public List<string> PathsRead { get; } = [];

        public byte[]? ReadAllBytes(string path)
        {
            PathsRead.Add(path);
            return TryGetValue(path, out string? text) ? Encoding.UTF8.GetBytes(text) : null;
        }

        public IReadOnlyList<string>? ListFileNames(string path) => null;
    }

    private sealed class RecordingKeyring : IKerberosKeyring
    {
        public List<string> Searched { get; } = [];

        public int? Search(int keyringId, string keyType, string description)
        {
            Searched.Add($"{keyringId}/{keyType}/{description}");
            return null;
        }

        public byte[]? ReadPayload(int keyId) => null;

        public IReadOnlyList<int>? ReadMembers(int keyringId) => null;

        public int? FindPersistentKeyring(uint userId) => null;
    }

    private sealed class RecordingKcm : IKerberosKcmConnector
    {
        public List<string> SocketPaths { get; } = [];

        public Stream? Connect(string socketPath)
        {
            SocketPaths.Add(socketPath);
            return null;
        }
    }

    private sealed class NoFileWriter : IKerberosFileWriter
    {
        public bool AppendAllBytes(string path, ReadOnlySpan<byte> bytes) => false;
    }

    private sealed class NoSrvRecords : IKerberosSrvLookup
    {
        public Task<IReadOnlyList<KerberosSrvRecord>> LookUpAsync(string name, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<KerberosSrvRecord>>([]);
    }

    /// <summary>A KDC transport that records each KDC it is asked to reach as <c>host:port</c> and never reaches it.</summary>
    private sealed class UnreachableKdc : IKerberosKdcTransport
    {
        public List<string> Contacted { get; } = [];

        public Task<byte[]> ExchangeDatagramAsync(string host, int port, ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
        {
            Contacted.Add($"{host}:{port}");
            throw new IOException("unreachable");
        }

        public Task<Stream> ConnectStreamAsync(string host, int port, CancellationToken cancellationToken)
        {
            Contacted.Add($"{host}:{port}");
            throw new IOException("unreachable");
        }
    }

    private static CachedCredential TicketGrantingTicket() => new()
    {
        Client = new KerberosPrincipal(1, Realm, ["alice"]),
        Server = KerberosKdcClient.TicketGrantingServer(Realm),
        SessionKey = new KerberosKey(18, new byte[32]),
        AuthenticationTime = DateTimeOffset.UtcNow.AddHours(-1),
        StartTime = DateTimeOffset.UnixEpoch,
        EndTime = DateTimeOffset.UtcNow.AddHours(1),
        RenewUntil = DateTimeOffset.UnixEpoch,
        IsEncryptedInSessionKey = false,
        Flags = KerberosTicketFlags.Forwardable,
        Addresses = [],
        AuthorizationData = [],
        Ticket = new KerberosTicket(Realm, new KerberosPrincipalName(2, ["krbtgt", Realm]), new KerberosEncryptedData(18, 1, [0xDE, 0xAD])).Encode(),
        SecondTicket = [],
    };

    /// <summary>An MS-KKDCP proxy that records each post as <c>host:port/path</c> and never answers.</summary>
    private sealed class RecordingProxy : IKerberosKdcProxyTransport
    {
        public List<string> Posted { get; } = [];

        public Task<byte[]> PostAsync(string host, int port, string path, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
        {
            Posted.Add($"{host}:{port}/{path}");
            throw new IOException("unreachable");
        }
    }
}
