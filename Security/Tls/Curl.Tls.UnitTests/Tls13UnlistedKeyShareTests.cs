namespace Curl.Tls;

/// <summary>BL-7460: key shares for groups the ClientHello does not list, as OpenSSL sends in Suite B mode.</summary>
[TestClass]
public sealed class Tls13UnlistedKeyShareTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Start_AShareForAGroupNotListed_IsSentOnlyWhereItIsAllowed(bool allowed)
    {
        using var client = HandshakeDriver.Client(HandshakeDriver.DefaultSettings with { SupportedGroups = [TlsNamedGroup.Secp256r1], KeyShareGroups = [TlsNamedGroup.X25519], MayShareUnlistedGroups = allowed });

        if (allowed)
        {
            Assert.IsNotEmpty(client.Start().MessagesToSend);
        }
        else
        {
            Assert.ThrowsExactly<ArgumentException>(() => client.Start());
        }
    }
}
