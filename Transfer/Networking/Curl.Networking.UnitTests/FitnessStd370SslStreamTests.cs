using System.Net;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-370 (BL-6594): on the SslStream route the Schannel build reports a first server record with a TLS content type and a
/// major version above 3 as <c>SEC_E_INVALID_PARAMETER</c> and any other malformed first record as <c>SEC_E_INVALID_TOKEN</c>
/// (measured with <c>C:\Windows\System32\curl.exe</c> 8.23.0 against a server that sent the hex after the ClientHello).
/// </summary>
[TestClass]
public sealed class FitnessStd370SslStreamTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    private const string InvalidParameter =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.";

    private static AuthenticationException MalformedFrame() =>
        new("Authentication failed, see inner exception.", new IOException("Cannot determine the frame size or a corrupted frame was received."));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("16090900040200000000", InvalidParameter)]
    [DataRow("16ff03000402000000", InvalidParameter)]
    [DataRow("16020000040200000000", InvalidToken)]
    [DataRow("16010300040200000000", InvalidToken)]
    public async Task AuthenticateAsClientAsync_WithAServerThatSendsOneMalformedRecordAndCloses_PrintsTheLineSchannelCurlPrints(string replyHex, string expectedLine)
    {
        Diagnostics.Arrange("server reply", replyHex);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await server.ReadAtLeastAsync(new byte[5], 5, throwOnEndOfStream: false);
            await server.WriteAsync(Convert.FromHexString(replyHex));
            await server.FlushAsync();
            await server.DisposeAsync();
        });

        var result = await new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true).AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        await client.DisposeAsync();
        await serverTask;

        Diagnostics.Assert("error message", expectedLine, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expectedLine, result.ErrorMessage);
    }

    [TestMethod]
    public void SchannelSslConnectError_ForAMalformedFrameMarkedAsRecordVersionAboveTls_IsInvalidParameter()
    {
        var message = TlsFailureMessages.SchannelSslConnectError(new ServerRecordVersionAboveTlsException(MalformedFrame()));

        Diagnostics.Assert("message", InvalidParameter, message);
        Assert.AreEqual(InvalidParameter, message);
    }

    [TestMethod]
    public void SchannelSslConnectError_ForAMalformedFrameNotMarked_IsInvalidToken()
    {
        Assert.AreEqual(InvalidToken, TlsFailureMessages.SchannelSslConnectError(MalformedFrame()));
    }

    [TestMethod]
    [DataRow("1609090004", true)]
    [DataRow("1404030004", true)]
    [DataRow("1704030004", true)]
    [DataRow("1609", true)]
    [DataRow("1603030004", false)]
    [DataRow("1602000004", false)]
    [DataRow("1309090004", false)]
    [DataRow("1809090004", false)]
    [DataRow("16", false)]
    [DataRow("", false)]
    public async Task FirstRecordVersionAboveTls_AfterReadingTheHeader_NamesATlsContentTypeWithMajorVersionAboveThree(string receivedHex, bool expected)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        var received = Convert.FromHexString(receivedHex);
        Diagnostics.Arrange("received", receivedHex);
        if (received.Length > 0)
        {
            await server.WriteAsync(received);
            await stream.ReadExactlyAsync(new byte[received.Length]);
        }

        Diagnostics.Assert("above TLS", expected, stream.FirstRecordVersionAboveTls);
        Assert.AreEqual(expected, stream.FirstRecordVersionAboveTls);
    }

    [TestMethod]
    public async Task FirstRecordVersionAboveTls_WhenTheHeaderArrivesInPieces_JudgesTheFirstTwoBytes()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        await server.WriteAsync(new byte[] { 0x16 });
        await stream.ReadExactlyAsync(new byte[1]);
        await server.WriteAsync(new byte[] { 0x09, 0x09, 0x00 });
        await stream.ReadExactlyAsync(new byte[3]);
        await server.WriteAsync(new byte[] { 0x03, 0x03 });
        await stream.ReadExactlyAsync(new byte[2]);

        Assert.IsTrue(stream.FirstRecordVersionAboveTls);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForAMalformedFrameAfterATlsRecordVersionAboveThree_MarksIt()
    {
        var failure = MalformedFrame();
        var named = SslStreamTlsProvider.NameRecordVersion(failure, await TransportThatReceivedAsync(0x16, 0x09));

        Assert.IsInstanceOfType<ServerRecordVersionAboveTlsException>(named);
        Assert.AreSame(failure, named.InnerException);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForAnyOtherFailureOrHeader_KeepsTheFailure()
    {
        var failure = new IOException("reset");

        Assert.AreSame(failure, SslStreamTlsProvider.NameRecordVersion(failure, await TransportThatReceivedAsync(0x16, 0x09)));
        var malformed = MalformedFrame();
        Assert.AreSame(malformed, SslStreamTlsProvider.NameRecordVersion(malformed, await TransportThatReceivedAsync(0x16, 0x02)));
    }

    private static async Task<ConnectionStream> TransportThatReceivedAsync(params byte[] bytes)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var stream = new ConnectionStream(new StreamConnection(client, null));
        await server.WriteAsync(bytes);
        await stream.ReadExactlyAsync(new byte[bytes.Length]);
        return stream;
    }
}
