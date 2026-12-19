using System.ComponentModel;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// CGR-223 (BL-3752): a fatal TLS alert after the handshake (certificate required, unknown CA)
/// fails the read with curl's own text, <c>OpenSSL SSL_read: ... alert ...</c> or Schannel's
/// <c>failed to read data from server: SEC_E_ILLEGAL_MESSAGE</c>, not the generic receive failure.
/// </summary>
[TestClass]
public sealed class Cgr223Tests
{
    private const int SecEIllegalMessage = unchecked((int)0x80090326);

    private static X509Certificate2 s_serverCertificate = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_serverCertificate = Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_serverCertificate.Dispose();

    [TestMethod]
    [DataRow(false, "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0")]
    [DataRow(true, "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000418:SSL routines::tlsv1 alert unknown ca, errno 0")]
    public void AlertReadFailure_InTheOpenSslBuild_NamesTheAlertTheClientCertificateImplies(bool presentedClientCertificate, string expected)
    {
        var failure = new IOException("read failed", new InvalidOperationException("SSL_ERROR_SSL"));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: false, presentedClientCertificate);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    public void AlertReadFailure_InTheOpenSslBuildWithoutAnInnerFailure_IsNull()
    {
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(new IOException("x"), matchesSchannelBuild: false, presentedClientCertificate: false));
    }

    [TestMethod]
    public void AlertReadFailure_InTheOpenSslBuildForASocketError_IsNull()
    {
        var failure = new IOException("x", new System.Net.Sockets.SocketException(10054));

        Assert.IsNull(TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: false, presentedClientCertificate: false));
    }

    [TestMethod]
    [DataRow(SecEIllegalMessage)]
    public void AlertReadFailure_InTheSchannelBuildForAnAlertStatus_ReportsTheFailedReadWithIllegalMessage(int status)
    {
        var failure = new IOException("x", new Win32Exception(status));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false);

        Assert.IsNotNull(message);
        Assert.StartsWith("schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received", message);
    }

    [TestMethod]
    public void AlertReadFailure_InTheSchannelBuildForAnyOtherFailure_IsNull()
    {
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(new IOException("x"), matchesSchannelBuild: true, presentedClientCertificate: false));
    }

    [TestMethod]
    [DataRow(SslProtocols.None)]
    [DataRow(SslProtocols.Tls12)]
    public async Task ReadAsync_AfterTheServerSendsGarbageRecords_FailsWithTheAlertText(SslProtocols serverProtocols)
    {
        var matchesSchannelBuild = OperatingSystem.IsWindows();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild);
        var clientHandshakeDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var serverTask = Task.Run(async () =>
        {
            var serverStream = new SslStream(server, leaveInnerStreamOpen: true);
            await serverStream.AuthenticateAsServerAsync(
                new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate, EnabledSslProtocols = serverProtocols });

            // The garbage record must reach the client only after its handshake has finished, so the
            // client meets it in ReadAsync and never inside its own last handshake read (BL-4655).
            await clientHandshakeDone.Task;
            await server.WriteAsync(GarbageApplicationDataRecord());
            return serverStream;
        });

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        clientHandshakeDone.SetResult();
        using var serverSide = await serverTask;
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(
            async () => await result.Connection!.ReadAsync(new byte[16], CancellationToken.None));

        Diagnostics.Act("message", failure.Message);
        // Linux names what OpenSSL said of the record, as curl does (STD-497); the platform stacks that say nothing keep the alert guess.
        // On Linux the error code and reason are the runtime's libssl's own (0A000119 or 0A000139 by OpenSSL version), so only
        // Curl's part and the error-string shape are pinned; FitnessStd497Tests pins the exact 0A000119 formatting.
        var expectedStart = matchesSchannelBuild ? "schannel: failed to read data from server: "
            : OperatingSystem.IsLinux() ? "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000"
            : "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C";
        Assert.StartsWith(expectedStart, failure.Message);
        if (OperatingSystem.IsLinux() && !matchesSchannelBuild)
        {
            Assert.Contains(":SSL routines::", failure.Message);
            Assert.EndsWith(", errno 0", failure.Message);
        }
    }

    // An application data record whose 64 bytes decrypt under no key. It must be long enough to hold
    // TLS 1.2's AES-GCM nonce and tag (24 bytes): Schannel reports a shorter one as
    // SEC_E_INCOMPLETE_MESSAGE, and a type it does not know as SEC_E_INVALID_TOKEN. The client can
    // negotiate TLS 1.2 here even with a server that also offers TLS 1.3, once other tests have
    // made TLS 1.2 connections to the same host name (BL-6132).
    private static byte[] GarbageApplicationDataRecord() => [0x17, 0x03, 0x03, 0x00, 0x40, .. Enumerable.Repeat((byte)0x5A, 64)];
}
