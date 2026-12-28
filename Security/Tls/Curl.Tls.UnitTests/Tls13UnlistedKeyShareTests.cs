namespace Curl.Tls;

/// <summary>BL-7460: key shares for groups the ClientHello does not list, as OpenSSL sends in Suite B mode.</summary>
[TestClass]
public sealed class Tls13UnlistedKeyShareTests
{
    private static readonly Tls13ClientSettings Unlisted = HandshakeDriver.DefaultSettings with { SupportedGroups = [TlsNamedGroup.Secp256r1], KeyShareGroups = [TlsNamedGroup.X25519] };

    [TestMethod]
    public void Start_AShareForAGroupNotListed_IsSentWhereAllowed()
    {
        using var client = HandshakeDriver.Client(Unlisted with { MayShareUnlistedGroups = true });

        Assert.IsNotEmpty(client.Start().BytesToSend);
    }

    [TestMethod]
    public void Client_AShareForAGroupNotListed_IsRefusedOtherwise() =>
        Assert.ThrowsExactly<ArgumentException>(() => HandshakeDriver.Client(Unlisted));
}
