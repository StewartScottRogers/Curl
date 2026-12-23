using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// The <c>-v</c> lines curl 8.24.0 writes around a DIGEST-MD5 challenge it cannot answer (STD-589, BL-7058):
/// the SSPI statuses are measured with the official Windows build over POP3.
/// </summary>
[TestClass]
public sealed class FitnessStd589DigestMd5Tests
{
    private const string IllegalMessage = "SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";
    private const string InvalidToken = "SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";
    private const string QopNotSupported = "SEC_E_QOP_NOT_SUPPORTED (0x8009030a) - The per-message Quality of Protection is not supported by the security package";

    [TestMethod]
    [DataRow("garbage", IllegalMessage)]
    [DataRow("   ", IllegalMessage)]
    [DataRow("nonce=\"a\",algorithm=md5-sess,realm=\"x", IllegalMessage)]
    [DataRow("nonce=\"a\",algorithm=md5-sess,", IllegalMessage)]
    [DataRow("nonce=\"a\",algorithm=", IllegalMessage)]
    [DataRow(",nonce=\"a\",algorithm=md5-sess", InvalidToken)]
    [DataRow(" ,nonce=\"a\",algorithm=md5-sess", InvalidToken)]
    [DataRow("qop=\"auth\",algorithm=md5-sess", InvalidToken)]
    [DataRow("nonce=\"\",qop=\"auth\",algorithm=md5-sess", InvalidToken)]
    [DataRow("nonce=\"a\",nonce=\"b\",algorithm=md5-sess", InvalidToken)]
    [DataRow("nonce=\"a\",algorithm=md5-sess,algorithm=md5-sess", InvalidToken)]
    [DataRow("nonce=\"a\",algorithm=md5", QopNotSupported)]
    [DataRow("nonce=\"a\",qop=\"auth\"", QopNotSupported)]
    [DataRow("nonce=\"a\",qop=\"auth-int\",algorithm=md5-sess", QopNotSupported)]
    [DataRow("nonce=\"a\",nonce=\"b\",algorithm=md5", QopNotSupported)]
    public async Task Respond_DigestMd5ChallengeSspiRefuses_CarriesTheSchannelLine(string challenge, string status)
    {
        SaslAuthenticationFailedException failure = await RefusalOfAsync("user", challenge);

        Assert.AreEqual("schannel: InitializeSecurityContext failed: " + status, failure.InfoLine);
        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
    }

    [TestMethod]
    public async Task Respond_DigestMd5UserSspiRefuses_CarriesTheInvalidTokenLine()
    {
        SaslAuthenticationFailedException failure = await RefusalOfAsync("us\u007fer", "nonce=\"a\",algorithm=md5-sess");

        Assert.AreEqual("schannel: InitializeSecurityContext failed: " + InvalidToken, failure.InfoLine);
    }

    [TestMethod]
    [DataRow(true, "DIGEST-MD5 handshake failure (empty challenge message)")]
    [DataRow(false, "")]
    public async Task Respond_EmptyDigestMd5Challenge_IsWordedOnlyByTheSspiBuild(bool asSspi, string reason)
    {
        ISaslExchange exchange = Begin(asSspi, "user");

        byte[]? answer = await exchange.RespondAsync(Array.Empty<byte>(), CancellationToken.None);

        Assert.IsNull(answer);
        Assert.AreEqual(reason, exchange.CancelReason);
    }

    private static ISaslExchange Begin(bool asSspi, string user) =>
        new SaslAuthenticator(Encoding.UTF8, () => "c", asSspi, securityContexts: null)
            .Begin("DIGEST-MD5", new SaslRequest(new NetworkCredential(user, "pw"), null, null, null, "imap", "server.example.test", 143));

    private static Task<SaslAuthenticationFailedException> RefusalOfAsync(string user, string challenge) =>
        Assert.ThrowsExactlyAsync<SaslAuthenticationFailedException>(
            () => Begin(asSspi: true, user).RespondAsync(Encoding.Latin1.GetBytes(challenge), CancellationToken.None).AsTask());
}
