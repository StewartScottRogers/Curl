using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins every curve name LibreSSL 4.4.1 takes in <c>--curves</c> beside those of <see cref="LibreSslGroupListTests" />, each
/// measured of curl 8.24.0 for Windows over HTTP/3 (BL-7330): its group, and whether a key share is made for it or the hello
/// that needs one fails.
/// </summary>
[TestClass]
public sealed class LibreSslCurveNameTests
{
    [TestMethod]
    [DataRow("sect163k1", 0x0001, false)]
    [DataRow("K-163", 0x0001, false)]
    [DataRow("sect163r1", 0x0002, false)]
    [DataRow("sect163r2", 0x0003, false)]
    [DataRow("B-163", 0x0003, false)]
    [DataRow("sect193r1", 0x0004, false)]
    [DataRow("sect193r2", 0x0005, false)]
    [DataRow("sect233k1", 0x0006, false)]
    [DataRow("K-233", 0x0006, false)]
    [DataRow("sect233r1", 0x0007, false)]
    [DataRow("B-233", 0x0007, false)]
    [DataRow("sect239k1", 0x0008, false)]
    [DataRow("sect283k1", 0x0009, false)]
    [DataRow("K-283", 0x0009, false)]
    [DataRow("sect283r1", 0x000a, false)]
    [DataRow("B-283", 0x000a, false)]
    [DataRow("sect409k1", 0x000b, false)]
    [DataRow("K-409", 0x000b, false)]
    [DataRow("sect409r1", 0x000c, false)]
    [DataRow("B-409", 0x000c, false)]
    [DataRow("sect571k1", 0x000d, false)]
    [DataRow("K-571", 0x000d, false)]
    [DataRow("sect571r1", 0x000e, false)]
    [DataRow("B-571", 0x000e, false)]
    [DataRow("secp160k1", 0x000f, false)]
    [DataRow("secp160r1", 0x0010, false)]
    [DataRow("secp160r2", 0x0011, false)]
    [DataRow("secp192k1", 0x0012, false)]
    [DataRow("prime192v1", 0x0013, false)]
    [DataRow("P-192", 0x0013, false)]
    [DataRow("secp224k1", 0x0014, true)]
    [DataRow("secp224r1", 0x0015, true)]
    [DataRow("P-224", 0x0015, true)]
    [DataRow("secp256k1", 0x0016, true)]
    [DataRow("brainpoolP256r1", 0x001a, true)]
    [DataRow("brainpoolP384r1", 0x001b, true)]
    [DataRow("brainpoolP512r1", 0x001c, true)]
    public void Parse_WithACurveName_OffersItsGroup(string name, int group, bool canShare)
    {
        var alone = LibreSslGroupList.Parse(name)!;
        var third = LibreSslGroupList.Parse("X25519:P-256:" + name)!;

        CollectionAssert.AreEqual(new[] { (ushort)group }, alone.Groups.ToArray());
        CollectionAssert.AreEqual(new[] { (ushort)group }, alone.KeyShares.ToArray());
        Assert.AreEqual(canShare, TlsNamedGroup.CanLibreSslShare((ushort)group));
        CollectionAssert.AreEqual(new ushort[] { 0x001d, 0x0017, (ushort)group }, third.Groups.ToArray());
        CollectionAssert.AreEqual(new ushort[] { 0x001d, 0x0017 }, third.KeyShares.ToArray());
    }

    [TestMethod]
    [DataRow("secp192r1")]
    [DataRow("K-256")]
    [DataRow("brainpoolP160r1")]
    [DataRow("brainpoolP224r1")]
    [DataRow("brainpoolP256t1")]
    [DataRow("prime239v1")]
    [DataRow("secp112r1")]
    [DataRow("sm2")]
    [DataRow("p-224")]
    [DataRow("BRAINPOOLP256R1")]
    [DataRow("X25519:b-571")]
    public void Parse_WithANameLibreSslDoesNotKnow_ReturnsNull(string value) => Assert.IsNull(LibreSslGroupList.Parse(value));
}
