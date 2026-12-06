using System.Net;
using System.Text;
using Curl.Kerberos;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Pins fitness finding STD-323: when SSPI answers an NTLM Type 2 message with no target
/// information with SEC_E_UNSUPPORTED_FUNCTION (reported as <see cref="SecurityContextStatus.NoMechanism" />),
/// the SASL handshake-failure line shows <c>Status=0x80090302</c>, as Git for Windows curl 8.22 does,
/// not SEC_E_SECPKG_NOT_FOUND (0x80090305).
/// </summary>
[TestClass]
public sealed class FitnessStd323Tests
{
    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static readonly byte[] Type1 = Convert.FromBase64String("TlRMTVNTUAABAAAAB4IIogAAAAAAAAAAAAAAAAAAAAAKAPRlAAAADw==");

    [TestMethod]
    public async Task RespondAsync_SspiAnswersUnsupportedFunctionToType2WithoutTargetInfo_WritesStatus0x80090302()
    {
        ScriptedSecurityContext context = new(new(SecurityContextStatus.ContinueNeeded, Type1), new(SecurityContextStatus.NoMechanism, []));
        ISaslExchange exchange = new SaslAuthenticator(Windows1252, new ScriptedSecurityContextFactory(context)) { WordsGssapiFailuresAsSspi = true }
            .Begin("NTLM", new SaslRequest(new NetworkCredential("test", "test"), AuthorizationIdentity: null, BearerToken: null, RequiredMechanism: null, "imap", "127.0.0.1"));
        await exchange.GetInitialResponseAsync(CancellationToken.None);

        SaslAuthenticationFailedException failure = await Assert.ThrowsExactlyAsync<SaslAuthenticationFailedException>(
            async () => await exchange.RespondAsync("type-2"u8.ToArray(), CancellationToken.None));

        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
        Assert.AreEqual("NTLM handshake failure (type-3 message): Status=0x80090302\n", failure.InfoLine);
    }
}
