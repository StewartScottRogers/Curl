using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins fitness finding STD-305 (BL-6437): the Windows LDAP build sends a URL's non-ASCII text
/// as the bytes the URL names, as curl 8.23.0's Unicode build does, not read as Windows-1252
/// and encoded to UTF-8 again.
/// </summary>
[TestClass]
public sealed class FitnessStd305Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(LdapDialect.WinLdap)]
    [DataRow(LdapDialect.OpenLdap)]
    public void Encode_CafeWithPercentEncodedUtf8_SendsTheUtf8BytesOnce(LdapDialect dialect)
    {
        string byteString = LdapWireText.ToByteString("cn=café");
        Diagnostics.Arrange("dialect", dialect);
        byte[] actual = LdapWireText.Encode(dialect, byteString);
        Diagnostics.Bytes("encoded", actual);
        Diagnostics.Assert("encoded", "63 6e 3d 63 61 66 c3 a9", Convert.ToHexString(actual));
        CollectionAssert.AreEqual(Hex.Bytes("63 6e 3d 63 61 66 c3 a9"), actual);
    }

    [TestMethod]
    public void Encode_WinLdapByteAbove0x7f_IsNotReadAsWindows1252()
    {
        byte[] actual = LdapWireText.Encode(LdapDialect.WinLdap, "\u0080");
        Diagnostics.Bytes("encoded", actual);
        CollectionAssert.AreEqual(Hex.Bytes("80"), actual);
    }
}
