using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins how <see cref="LibreSslGroupList" /> reads <c>--curves</c>: each row the <c>supported_groups</c> and <c>key_share</c>
/// lists curl 8.24.0's official Windows build (LibreSSL 4.4.1) sent with <c>--http3-only</c>, or its exit 59 (measured 2026-12-24, BL-7322).
/// </summary>
[TestClass]
public sealed class LibreSslGroupListTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("X25519", new ushort[] { 0x001d }, new ushort[] { 0x001d })]
    [DataRow("X25519MLKEM768", new ushort[] { 0x11ec }, new ushort[] { 0x11ec })]
    [DataRow("X25519:X25519MLKEM768", new ushort[] { 0x001d, 0x11ec }, new ushort[] { 0x001d, 0x11ec })]
    [DataRow("P-384", new ushort[] { 0x0018 }, new ushort[] { 0x0018 })]
    [DataRow("P-256:P-384:X25519", new ushort[] { 0x0017, 0x0018, 0x001d }, new ushort[] { 0x0017, 0x0018 })]
    [DataRow("P-521:X25519MLKEM768:X25519", new ushort[] { 0x0019, 0x11ec, 0x001d }, new ushort[] { 0x0019, 0x11ec })]
    [DataRow("prime256v1:P-521", new ushort[] { 0x0017, 0x0019 }, new ushort[] { 0x0017, 0x0019 })]
    [DataRow("secp384r1", new ushort[] { 0x0018 }, new ushort[] { 0x0018 })]
    [DataRow("secp521r1", new ushort[] { 0x0019 }, new ushort[] { 0x0019 })]
    [DataRow("X25519:X25519", new ushort[] { 0x001d, 0x001d }, new ushort[] { 0x001d, 0x001d })]
    [DataRow("X25519:P-256:X25519", new ushort[] { 0x001d, 0x0017, 0x001d }, new ushort[] { 0x001d, 0x0017 })]
    public void Parse_WithAnAcceptedValue_OffersTheMeasuredGroupsAndKeyShares(string value, ushort[] groups, ushort[] keyShares)
    {
        Diagnostics.Arrange("--curves", value);

        var offered = LibreSslGroupList.Parse(value);

        Diagnostics.Assert("offered", "a list", offered is null ? "null" : "a list");
        Assert.IsNotNull(offered);
        CollectionAssert.AreEqual(groups, offered.Groups.ToArray());
        CollectionAssert.AreEqual(keyShares, offered.KeyShares.ToArray());
    }

    [TestMethod]
    [DataRow("bogus")]
    [DataRow("?bogus")]
    [DataRow("-X25519")]
    [DataRow("*X25519:P-256")]
    [DataRow("DEFAULT")]
    [DataRow("X25519/P-256")]
    [DataRow("P-256,X25519")]
    [DataRow("X25519:")]
    [DataRow(":X25519")]
    [DataRow("X25519::P-256")]
    [DataRow("X25519:bogus")]
    [DataRow("x25519")]
    [DataRow("p-256")]
    [DataRow("x25519mlkem768")]
    [DataRow("secp256r1")]
    [DataRow("X448")]
    [DataRow("ffdhe2048")]
    [DataRow("MLKEM768")]
    [DataRow("SecP256r1MLKEM768")]
    [DataRow("brainpoolP256r1tls13")]
    public void Parse_WithAValueLibreSslRefuses_ReturnsNull(string value)
    {
        Diagnostics.Arrange("--curves", value);

        var offered = LibreSslGroupList.Parse(value);

        Diagnostics.Assert("offered", "null", offered is null ? "null" : "a list");
        Assert.IsNull(offered);
    }
}
