using System.Text;
using Curl.Conformance.Extended.DnsQuery.Encrypted;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Memcached;

/// <summary>
/// <c>memcacheds://</c> over a real TLS handshake: the certificate is checked before anything is sent (case C4 of the
/// memcached specification), and the bytes of its cases M1 to M17 and L1 are those of <c>memcached://</c>.
/// </summary>
[TestClass]
public sealed class MemcachedsTransferCases
{
    [TestMethod]
    public async Task UntrustedCertificate_IsExit60WithNothingSent()
    {
        using System.Security.Cryptography.X509Certificates.X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");

        // The refusal front end serves TLS itself and fails the case if a byte arrives inside it.
        DnsTlsRefusalServer server = new(certificate);

        CurlRunResult result = await RunAsync(ReferenceRoute.Tcp(11211, server), "-sS", "memcacheds://localhost/flush_all");

        Assert.AreEqual(60, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
        Assert.IsTrue(server.CurlRefusedTheCertificate);
    }

    [TestMethod]
    public async Task CertificateNamedByCacert_IsTrusted()
    {
        using System.Security.Cryptography.X509Certificates.X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        string directory = TransferSurfaceCaseRun.CreateTemporaryDirectory();
        try
        {
            string file = Path.Combine(directory, "ca.pem");
            File.WriteAllText(file, certificate.ExportCertificatePem());

            CurlRunResult result = await RunAsync(ReferenceRoute.Tls(11211, new MemcachedReferenceStandIn("OK\r\n"), certificate), "-sS", "--cacert", file, "memcacheds://localhost/flush_all");

            Assert.AreEqual(0, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
            Assert.AreEqual("OK\n", Encoding.UTF8.GetString(result.StandardOutput));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    [DataRow("/set/greeting", "hello", "STORED\r\n", 0, DisplayName = "M1")]
    [DataRow("/get/greeting", null, "VALUE greeting 0 5\r\nhello\r\nEND\r\n", 0, DisplayName = "M2")]
    [DataRow("/get/missing", null, "END\r\n", 78, DisplayName = "M3")]
    [DataRow("/add/greeting", "again", "NOT_STORED\r\n", 25, DisplayName = "M4")]
    [DataRow("/set/caf%C3%A9?flags=7&exptime=60", "", "STORED\r\n", 0, DisplayName = "M5")]
    [DataRow("/get/caf%C3%A9", null, "VALUE café 7 0\r\n\r\nEND\r\n", 0, DisplayName = "M6")]
    [DataRow("/append/greeting", "\nEND", "STORED\r\n", 0, DisplayName = "M7")]
    [DataRow("/get/greeting", null, "VALUE greeting 0 9\r\nhello\nEND\r\nEND\r\n", 0, DisplayName = "M8")]
    [DataRow("/set/visits", "9", "STORED\r\n", 0, DisplayName = "M9")]
    [DataRow("/incr/visits/1", null, "10\r\n", 0, DisplayName = "M10")]
    [DataRow("/decr/visits/50", null, "0\r\n", 0, DisplayName = "M11")]
    [DataRow("/incr/greeting/1", null, "CLIENT_ERROR cannot increment or decrement non-numeric value\r\n", 8, DisplayName = "M12")]
    [DataRow("/touch/greeting?exptime=-1", null, "TOUCHED\r\n", 0, DisplayName = "M13")]
    [DataRow("/get/greeting", null, "END\r\n", 78, DisplayName = "M14")]
    [DataRow("/delete/visits", null, "DELETED\r\n", 0, DisplayName = "M15")]
    [DataRow("/delete/visits", null, "NOT_FOUND\r\n", 78, DisplayName = "M16")]
    [DataRow("/flush_all", null, "OK\r\n", 0, DisplayName = "M17")]
    public async Task Command_InsideTls_SendsAndWritesWhatItDoesOverTcp(string path, string? data, string reply, int exitCode)
    {
        string[] options = data is null ? ["-sS"] : ["-sS", "-d", data];
        using System.Security.Cryptography.X509Certificates.X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");

        CurlRunResult plain = await RunAsync(ReferenceRoute.Tcp(11211, new MemcachedReferenceStandIn(reply)), [.. options, "memcached://localhost" + path]);
        CurlRunResult secure = await RunAsync(ReferenceRoute.Tls(11211, new MemcachedReferenceStandIn(reply), certificate), [.. options, "-k", "memcacheds://localhost" + path]);

        Assert.AreEqual(exitCode, plain.ExitCode);
        Assert.AreEqual(exitCode, secure.ExitCode);
        Assert.IsNotEmpty(secure.Exchanges.Single().ClientBytes);
        CollectionAssert.AreEqual(plain.Exchanges.Single().ClientBytes, secure.Exchanges.Single().ClientBytes);
        CollectionAssert.AreEqual(plain.StandardOutput, secure.StandardOutput);
    }

    [TestMethod]
    public async Task Login_InsideTls_SendsTheSpecificationsBytes()
    {
        using System.Security.Cryptography.X509Certificates.X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        MemcachedReferenceStandIn server = new("CLIENT_ERROR unauthenticated\r\n", "STORED\r\n", "OK\r\n");

        CurlRunResult result = await RunAsync(ReferenceRoute.Tls(11211, server, certificate), "-sS", "-k", "-u", "alice:s3cret", "memcacheds://localhost/flush_all");

        Assert.AreEqual(0, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
        Assert.AreEqual("version\r\nset auth 0 0 12\r\nalice s3cret\r\nflush_all\r\n", Encoding.UTF8.GetString(result.Exchanges.Single().ClientBytes));
    }

    private static Task<CurlRunResult> RunAsync(ReferenceRoute route, params string[] arguments) =>
        ExtendedConformanceHarness.RunAsync(InProcessCurl.RunAsync, [route], arguments);
}
