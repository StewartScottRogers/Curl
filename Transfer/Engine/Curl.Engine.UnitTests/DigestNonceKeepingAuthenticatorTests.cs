using System.Text;
using Curl.Authentication;
using Curl.Protocol.Abstractions;

namespace Curl.Engine.UnitTests;

/// <summary>Pins that the engine's authenticators pass on whether a refused Digest answer's nonce is kept (BL-7596).</summary>
[TestClass]
public sealed class DigestNonceKeepingAuthenticatorTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void KeepsNonceOfRefusedDigestAnswer_ThroughEveryWrapper_IsTheDigestAuthenticators(bool matchesSspiBuild)
    {
        IHttpAuthenticator digest = new DigestAuthenticator(Encoding.UTF8, () => "c", matchesSspiBuild: matchesSspiBuild);
        IHttpAuthenticator wrapped = new HttpSignatureHttpAuthenticator(
            new AwsSigV4HttpAuthenticator(digest, new AwsSigV4Signer(TimeProvider.System, Encoding.UTF8)),
            TimeProvider.System);

        Assert.AreEqual(matchesSspiBuild, wrapped.KeepsNonceOfRefusedDigestAnswer);
    }
}
