using System.Security.Cryptography;
using static Curl.Tls.HandshakeDriver;

namespace Curl.Tls;

/// <summary>
/// Pins the TLS 1.3 key shares LibreSSL makes on curves TLS 1.3 leaves out (measured with curl 8.24.0 for Windows, BL-7330):
/// secp224k1, secp224r1 and secp256k1 against answers made with OpenSSL 3.0.13 (<c>openssl ecparam -genkey</c>,
/// <c>openssl pkeyutl -derive</c>), and that only a client that offers groups as LibreSSL does takes them.
/// </summary>
[TestClass]
public sealed class LibreSslCurveKeyShareTests
{
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // Apple's cryptography has none of the three curves.
    [DataRow(
        TlsNamedGroup.Secp224k1,
        "1.3.132.0.32",
        "00565ff596ceff7783667e10f1970697e8427b04dea6a4e58f2128e09d",
        "048fed48ec212f99f27d30930c34e3fd08472be126cbe352c91bd5ce4ded0e95f46d0a0b286899f5ace4611095b719ef747bd75a390170c249",
        "0478e738aa958417e5dae920a30c749adddb179276538cbc1261c1f4ada16edca57d1ad2a0ab28ad2225879c9924f8b354c610b6ab2c4c4388",
        "ba1135dd0193e88f51fe0ef866c162d45c100ca24f6797221ea716c6")]
    [DataRow(
        TlsNamedGroup.Secp224r1,
        "1.3.132.0.33",
        "0f2365fdb2efd3187e2bb25fff344684482bc8d109674cde28e4078a",
        "04e6dd064785f6243e78f25ee6fb98e66aec76bc4318fadd372002e58031568cb3263fd50e77622af5e093965491481d29a4bd48dde47476cb",
        "04d457714aae1a5598e6e1ad9afdebffac067048a47c96d790bf5789e45c56932c9cc336ffb1a748954270d695fcb7478f436c547b12baa337",
        "51ee257bf230fa332ad32d795b26d6b3d31d166ba1430f1d6cc7b843")]
    [DataRow(
        TlsNamedGroup.Secp256k1,
        "1.3.132.0.10",
        "c2490c785c89120cd0dceb5c280941b758166293e3bb879d0f4ee5bdd33e1474",
        "048d647c55993008e98cd955fc3826f04c3f47cee0f6536c09ea632d40d2f28ed51b030a3b0dea5610037642bdce1a7ff977178cdb83d41b69fe84f12d3e160f87",
        "04a0a8072a1a8420cce9c1b5024718b954d42cb1f96050fa025a9435ff20109d70e9813705f0de4d189e1eac87349fc0252b6b6f935ce0fb1b787d2f19a0b6cad8",
        "8596b42c4030b0d0936a1fa60acf5b7fe6a8d638c23bb47f67e56903087b6e25")]
    public void AShareMatchesOpenSslsKnownAnswer(int group, string curveOid, string privateKey, string publicKey, string peerPublicKey, string sharedSecret)
    {
        using var share = new EcdhKeyShare((ushort)group, ImportKey(curveOid, Convert.FromHexString(privateKey), Convert.FromHexString(publicKey)));

        Assert.AreEqual(publicKey, Convert.ToHexStringLower(share.PublicKey));
        Assert.AreEqual(sharedSecret, Convert.ToHexStringLower(share.ComputeSharedSecret(Convert.FromHexString(peerPublicKey))!));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(TlsNamedGroup.Secp224k1, 57, 28)]
    [DataRow(TlsNamedGroup.Secp224r1, 57, 28)]
    [DataRow(TlsNamedGroup.Secp256k1, 65, 32)]
    public void AShareAgreesWithItsPeerAndRefusesAPointOffTheCurve(int group, int publicKeyLength, int secretLength)
    {
        using Tls13KeyShare share = SystemTlsRandomSource.Instance.CreateKeyShare((ushort)group);
        using Tls13KeyShare peer = SystemTlsRandomSource.Instance.CreateKeyShare((ushort)group);
        byte[] offCurve = [.. peer.PublicKey];
        offCurve[^1] ^= 0x01;

        Assert.AreEqual(publicKeyLength, share.PublicKey.Length);
        Assert.AreEqual(secretLength, share.ComputeSharedSecret(peer.PublicKey)!.Length);
        CollectionAssert.AreEqual(share.ComputeSharedSecret(peer.PublicKey), peer.ComputeSharedSecret(share.PublicKey));
        Assert.IsNull(share.ComputeSharedSecret(offCurve));
    }

    [TestMethod]
    [DataRow(0x0000, false, false)]
    [DataRow(0x0001, true, false)]
    [DataRow(0x0013, true, false)]
    [DataRow(TlsNamedGroup.Secp224k1, true, true)]
    [DataRow(TlsNamedGroup.Secp224r1, true, true)]
    [DataRow(TlsNamedGroup.Secp256k1, true, true)]
    [DataRow(TlsNamedGroup.Secp521r1, true, true)]
    [DataRow(TlsNamedGroup.BrainpoolP512r1, true, true)]
    [DataRow(TlsNamedGroup.X25519, true, true)]
    [DataRow(TlsNamedGroup.X448, false, false)]
    [DataRow(TlsNamedGroup.BrainpoolP256r1Tls13, false, false)]
    [DataRow(TlsNamedGroup.X25519MlKem768, true, true)]
    [DataRow(TlsNamedGroup.SecP256r1MlKem768, false, false)]
    public void LibreSslOffersAndSharesTheMeasuredGroups(int group, bool offers, bool shares)
    {
        Assert.AreEqual(offers, TlsNamedGroup.CanLibreSslOffer((ushort)group));
        Assert.AreEqual(shares, TlsNamedGroup.CanLibreSslShare((ushort)group));
    }

    [TestMethod]
    [DataRow(TlsNamedGroup.BrainpoolP256r1)]
    [DataRow(TlsNamedGroup.BrainpoolP384r1)]
    [DataRow(TlsNamedGroup.BrainpoolP512r1)]
    public void HandshakeCompletesOnABrainpoolCurveWithAndWithoutAHelloRetryRequest(int group) => AssertHandshakeCompletesOn((ushort)group);

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(TlsNamedGroup.Secp224k1)]
    [DataRow(TlsNamedGroup.Secp224r1)]
    [DataRow(TlsNamedGroup.Secp256k1)]
    public void HandshakeCompletesOnASecCurveWithAndWithoutAHelloRetryRequest(int group) => AssertHandshakeCompletesOn((ushort)group);

    [TestMethod]
    public void OnlyAClientThatOffersGroupsAsLibreSslTakesThem()
    {
        Tls13ClientSettings openSsl = DefaultSettings with { SupportedGroups = [TlsNamedGroup.X25519, 0x0001] };

        Assert.ThrowsExactly<ArgumentException>(() => Client(openSsl));
        using Tls13ClientHandshake offered = Client(openSsl with { OffersGroupsAsLibreSsl = true });
        Assert.ThrowsExactly<ArgumentException>(() => Client(openSsl with { OffersGroupsAsLibreSsl = true, KeyShareGroups = [0x0001] }));
        Assert.ThrowsExactly<ArgumentException>(() => Client(DefaultSettings with { OffersGroupsAsLibreSsl = true, SupportedGroups = [TlsNamedGroup.X25519, TlsNamedGroup.X448] }));
    }

    private static void AssertHandshakeCompletesOn(ushort group)
    {
        foreach (ushort[] keyShares in new ushort[][] { [group], [TlsNamedGroup.X25519] })
        {
            Tls13TestServer server = new(TestServerCredential.Ed25519()) { Group = group };
            using Tls13ClientHandshake client = Client(DefaultSettings with
            {
                OffersGroupsAsLibreSsl = true,
                SupportedGroups = [TlsNamedGroup.X25519, group],
                KeyShareGroups = keyShares,
            });

            Tls13HandshakeOutput output = Run(client, server);

            Assert.IsTrue(output.IsComplete);
            Assert.AreEqual<ushort?>(group, client.NegotiatedGroup);
            Assert.AreEqual(keyShares[0] != group, server.SentHelloRetryRequest);
        }
    }

    // CNG takes a secp224k1 coordinate and scalar as 29 bytes: the coordinate with a zero byte after it, the scalar with one before it.
    private static ECDiffieHellman ImportKey(string curveOid, byte[] privateKey, byte[] publicKey)
    {
        int length = publicKey.Length / 2;
        int platformLength = OperatingSystem.IsWindows() && curveOid == "1.3.132.0.32" ? length + 1 : length;
        byte[] scalar = new byte[platformLength];
        privateKey.AsSpan(privateKey.Length - length).CopyTo(scalar.AsSpan(platformLength - length));
        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.CreateFromValue(curveOid),
            D = scalar,
            Q = new ECPoint { X = Padded(publicKey.AsSpan(1, length), platformLength), Y = Padded(publicKey.AsSpan(1 + length), platformLength) },
        });
    }

    private static byte[] Padded(ReadOnlySpan<byte> coordinate, int length)
    {
        byte[] padded = new byte[length];
        coordinate.CopyTo(padded);
        return padded;
    }
}
