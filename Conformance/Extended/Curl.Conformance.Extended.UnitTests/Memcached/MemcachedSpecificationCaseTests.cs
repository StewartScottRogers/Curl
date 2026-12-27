using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance.Extended.DnsQuery.Encrypted;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Memcached;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.Memcached;

/// <summary>
/// The cases of the memcached specification shared with Surl (version 3), each through the whole curl command line against
/// <see cref="MemcachedReferenceServer" />, over TCP and TLS. Every expected byte, output and exit code is taken from the
/// specification's tables.
/// </summary>
[TestClass]
public sealed class MemcachedSpecificationCaseTests
{
    private const int Port = 11211;

    private const string Account = "alice s3cret";

    // The cases M1 to M17, in the specification's order on one empty cache: path, -d's data, request, reply, output, exit.
    private static readonly (string Case, string Path, string? Data, string Request, string Reply, string Output, int ExitCode)[] Commands =
    [
        ("M1", "/set/greeting", "hello", "set greeting 0 0 5\r\nhello\r\n", "STORED\r\n", "STORED\n", 0),
        ("M2", "/get/greeting", null, "get greeting\r\n", "VALUE greeting 0 5\r\nhello\r\nEND\r\n", "hello", 0),
        ("M3", "/get/missing", null, "get missing\r\n", "END\r\n", "", 78),
        ("M4", "/add/greeting", "again", "add greeting 0 0 5\r\nagain\r\n", "NOT_STORED\r\n", "", 25),
        ("M5", "/set/caf%C3%A9?flags=7&exptime=60", "", "set café 7 60 0\r\n\r\n", "STORED\r\n", "STORED\n", 0),
        ("M6", "/get/caf%C3%A9", null, "get café\r\n", "VALUE café 7 0\r\n\r\nEND\r\n", "", 0),
        ("M7", "/append/greeting", "\nEND", "append greeting 0 0 4\r\n\nEND\r\n", "STORED\r\n", "STORED\n", 0),
        ("M8", "/get/greeting", null, "get greeting\r\n", "VALUE greeting 0 9\r\nhello\nEND\r\nEND\r\n", "hello\nEND", 0),
        ("M9", "/set/visits", "9", "set visits 0 0 1\r\n9\r\n", "STORED\r\n", "STORED\n", 0),
        ("M10", "/incr/visits/1", null, "incr visits 1\r\n", "10\r\n", "10\n", 0),
        ("M11", "/decr/visits/50", null, "decr visits 50\r\n", "0\r\n", "0\n", 0),
        ("M12", "/incr/greeting/1", null, "incr greeting 1\r\n", "CLIENT_ERROR cannot increment or decrement non-numeric value\r\n", "", 8),
        ("M13", "/touch/greeting?exptime=-1", null, "touch greeting -1\r\n", "TOUCHED\r\n", "TOUCHED\n", 0),
        ("M14", "/get/greeting", null, "get greeting\r\n", "END\r\n", "", 78),
        ("M15", "/delete/visits", null, "delete visits\r\n", "DELETED\r\n", "DELETED\n", 0),
        ("M16", "/delete/visits", null, "delete visits\r\n", "NOT_FOUND\r\n", "", 78),
        ("M17", "/flush_all", null, "flush_all\r\n", "OK\r\n", "OK\n", 0),
    ];

    [TestMethod]
    [SpecRequirement("Memcached:case-M1")]
    [SpecRequirement("Memcached:case-M2")]
    [SpecRequirement("Memcached:case-M3")]
    [SpecRequirement("Memcached:case-M4")]
    [SpecRequirement("Memcached:case-M5")]
    [SpecRequirement("Memcached:case-M6")]
    [SpecRequirement("Memcached:case-M7")]
    [SpecRequirement("Memcached:case-M8")]
    [SpecRequirement("Memcached:case-M9")]
    [SpecRequirement("Memcached:case-M10")]
    [SpecRequirement("Memcached:case-M11")]
    [SpecRequirement("Memcached:case-M12")]
    [SpecRequirement("Memcached:case-M13")]
    [SpecRequirement("Memcached:case-M14")]
    [SpecRequirement("Memcached:case-M15")]
    [SpecRequirement("Memcached:case-M16")]
    [SpecRequirement("Memcached:case-M17")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes(string scheme)
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        MemcachedReferenceServer server = new();

        foreach (var (name, path, data, request, reply, output, exitCode) in Commands)
        {
            string[] options = data is null ? [] : ["-d", data];
            CurlRunResult result = await RunAsync(server, certificate, scheme, [.. options, $"{scheme}://localhost{path}"]);

            Assert.AreEqual(exitCode, result.ExitCode, $"{name}: {Text(result.StandardError)}");
            Assert.AreEqual(request, Text(result.Exchanges.Single().ClientBytes), $"{name}: request");
            Assert.AreEqual(reply, Text(result.Exchanges.Single().ServerBytes), $"{name}: reply");
            Assert.AreEqual(output, Text(result.StandardOutput), $"{name}: output");
        }
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-L1")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task LoginCaseL1_RightPassword_LogsInThenRunsTheCommand(string scheme)
    {
        CurlRunResult result = await RunOnceAsync(new MemcachedReferenceServer(Account), scheme, "-u", "alice:s3cret", $"{scheme}://localhost/flush_all");

        AssertLogin(result, 0, "version\r\nset auth 0 0 12\r\nalice s3cret\r\nflush_all\r\n", "CLIENT_ERROR unauthenticated\r\nSTORED\r\nOK\r\n", "OK\n");
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-L2")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task LoginCaseL2_WrongPassword_EndsWithExit67(string scheme)
    {
        CurlRunResult result = await RunOnceAsync(new MemcachedReferenceServer(Account), scheme, "-u", "alice:wrong", $"{scheme}://localhost/flush_all");

        AssertLogin(result, 67, "version\r\nset auth 0 0 11\r\nalice wrong\r\n", "CLIENT_ERROR unauthenticated\r\nCLIENT_ERROR authentication failure\r\n", string.Empty);
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-L3")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task LoginCaseL3_NoUser_EndsWithExit67(string scheme)
    {
        CurlRunResult result = await RunOnceAsync(new MemcachedReferenceServer(Account), scheme, $"{scheme}://localhost/get/greeting");

        AssertLogin(result, 67, "get greeting\r\n", "CLIENT_ERROR unauthenticated\r\n", string.Empty);
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-L4")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task LoginCaseL4_ServerWithoutALogin_NeverGetsThePassword(string scheme)
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        MemcachedReferenceServer server = new();

        CurlRunResult result = await RunAsync(server, certificate, scheme, ["-u", "alice:s3cret", $"{scheme}://localhost/flush_all"]);
        CurlRunResult item = await RunAsync(server, certificate, scheme, [$"{scheme}://localhost/get/auth"]);

        AssertLogin(result, 0, "version\r\nflush_all\r\n", "VERSION 1.6.39\r\nOK\r\n", "OK\n");
        Assert.AreEqual(78, item.ExitCode, "no item auth was stored");
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-C1")]
    [SpecRequirement("Memcached:case-C2")]
    [SpecRequirement("Memcached:case-C3")]
    [SpecRequirement("Memcached:case-C5")]
    [SpecRequirement("Memcached:case-C7")]
    [DataRow(3, "/get/two%20words", null, DisplayName = "C1 a space")]
    [DataRow(3, "/get/{251}", null, DisplayName = "C1 251 bytes")]
    [DataRow(3, "/fetch/greeting", null, DisplayName = "C2 unknown command")]
    [DataRow(3, "/get/greeting?colour=red", null, DisplayName = "C2 unknown key")]
    [DataRow(2, "/set/greeting", null, DisplayName = "C3")]
    [DataRow(2, "/get/greeting", "x", DisplayName = "C5")]
    [DataRow(3, "/touch/greeting?exptime=2147483648", null, DisplayName = "C7 above")]
    [DataRow(3, "/touch/greeting?exptime=-2147483649", null, DisplayName = "C7 below")]
    public async Task RefusedCase_EndsWithItsExitCodeAndSendsNothing(int exitCode, string path, string? data)
    {
        string[] options = data is null ? [] : ["-d", data];
        string url = "memcached://localhost" + path.Replace("{251}", new string('k', 251), StringComparison.Ordinal);

        CurlRunResult result = await RunOnceAsync(new MemcachedReferenceServer(), "memcached", [.. options, url]);

        Assert.AreEqual(exitCode, result.ExitCode, Text(result.StandardError));
        Assert.IsEmpty(result.Exchanges, "no connection is opened");
        Assert.IsEmpty(result.StandardOutput);
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-C4")]
    public async Task CaseC4_UntrustedCertificate_EndsWithExit60()
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        DnsTlsRefusalServer server = new(certificate);

        CurlRunResult result = await ExtendedConformanceHarness.RunAsync(
            InProcessCurl.RunAsync, [ReferenceRoute.Tcp(Port, server)], ["-sS", "memcacheds://localhost/get/greeting"]);

        Assert.AreEqual(60, result.ExitCode, Text(result.StandardError));
        Assert.IsTrue(server.CurlRefusedTheCertificate);
    }

    [TestMethod]
    [SpecRequirement("Memcached:case-C6")]
    public async Task CaseC6_UploadToSetSlash_TakesTheFilesNameButDataDoesNot()
    {
        using TemporaryFolder folder = new();
        string note = folder.Write("note.txt", "text"u8.ToArray());

        CurlRunResult upload = await RunOnceAsync(new MemcachedReferenceServer(), "memcached", "-T", note, "memcached://localhost/set/");
        CurlRunResult data = await RunOnceAsync(new MemcachedReferenceServer(), "memcached", "-d", "x", "memcached://localhost/set/");

        Assert.AreEqual(0, upload.ExitCode, Text(upload.StandardError));
        Assert.AreEqual("set note.txt 0 0 4\r\ntext\r\n", Text(upload.Exchanges.Single().ClientBytes));
        Assert.AreEqual(3, data.ExitCode, Text(data.StandardError));
        Assert.IsEmpty(data.Exchanges);
    }

    [TestMethod]
    [SpecRequirement("Memcached:one-connection")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task SeveralUrls_GoOverOneConnectionInOrder(string scheme)
    {
        CurlRunResult result = await RunOnceAsync(
            new MemcachedReferenceServer(Account), scheme, "-u", "alice:s3cret", $"{scheme}://localhost/flush_all", $"{scheme}://localhost/get/missing", $"{scheme}://localhost/version");

        Assert.AreEqual(0, result.ExitCode, Text(result.StandardError));
        Assert.AreEqual("version\r\nset auth 0 0 12\r\nalice s3cret\r\nflush_all\r\nget missing\r\nversion\r\n", Text(result.Exchanges.Single().ClientBytes));
    }

    [TestMethod]
    [SpecRequirement("Memcached:binary-value")]
    [DataRow("memcached")]
    [DataRow("memcacheds")]
    public async Task UploadOfSeveralHundredKilobytesOfEveryByte_ComesBackAsStored(string scheme)
    {
        using TemporaryFolder folder = new();
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        byte[] value = [.. Enumerable.Range(0, 300_000).Select(index => (byte)index)];
        string stored = folder.Write("value.bin", value);
        string fetched = Path.Combine(folder.Name, "fetched.bin");
        MemcachedReferenceServer server = new();

        CurlRunResult set = await RunAsync(server, certificate, scheme, ["-T", stored, $"{scheme}://localhost/set/blob"]);
        CurlRunResult get = await RunAsync(server, certificate, scheme, ["-o", fetched, $"{scheme}://localhost/get/blob"]);

        Assert.AreEqual(0, set.ExitCode, Text(set.StandardError));
        Assert.AreEqual(0, get.ExitCode, Text(get.StandardError));
        CollectionAssert.AreEqual(value, File.ReadAllBytes(fetched));
    }

    private static void AssertLogin(CurlRunResult result, int exitCode, string request, string reply, string output)
    {
        Assert.AreEqual(exitCode, result.ExitCode, Text(result.StandardError));
        Assert.AreEqual(request, Text(result.Exchanges.Single().ClientBytes), "request");
        Assert.AreEqual(reply, Text(result.Exchanges.Single().ServerBytes), "reply");
        Assert.AreEqual(output, Text(result.StandardOutput), "output");
    }

    private static async Task<CurlRunResult> RunOnceAsync(MemcachedReferenceServer server, string scheme, params string[] arguments)
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        return await RunAsync(server, certificate, scheme, arguments);
    }

    // -k on memcacheds: the reference server's certificate is self-signed.
    private static Task<CurlRunResult> RunAsync(MemcachedReferenceServer server, X509Certificate2 certificate, string scheme, string[] arguments)
    {
        bool secure = scheme == "memcacheds";
        ReferenceRoute route = secure ? ReferenceRoute.Tls(Port, server, certificate) : ReferenceRoute.Tcp(Port, server);
        string[] options = secure ? ["-sS", "-k"] : ["-sS"];
        return ExtendedConformanceHarness.RunAsync(InProcessCurl.RunAsync, [route], [.. options, .. arguments]);
    }

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    private sealed class TemporaryFolder : IDisposable
    {
        public string Name { get; } = Directory.CreateTempSubdirectory("curl-memcached-").FullName;

        public string Write(string file, byte[] content)
        {
            string path = Path.Combine(Name, file);
            File.WriteAllBytes(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(Name, recursive: true);
    }
}
