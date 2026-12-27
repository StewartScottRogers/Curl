using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins fitness finding STD-306 (BL-6438): a DN that is not plain printable ASCII is written
/// as <c>DN:: &lt;base64 of its bytes&gt;</c> on both builds, as curl 8.23.0 does, by the same
/// rule as an attribute value; on Windows it no longer goes through Windows-1252.
/// </summary>
[TestClass]
public sealed class FitnessStd306Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(LdapDialect.WinLdap, "63 6e 3d 63 61 66 c3 a9 2c 6f 75 3d 70 65 6f 70 6c 65 2c 64 63 3d 65 78 61 6d 70 6c 65 2c 64 63 3d 6f 72 67", "DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn\n")]
    [DataRow(LdapDialect.OpenLdap, "63 6e 3d 63 61 66 c3 a9 2c 6f 75 3d 70 65 6f 70 6c 65 2c 64 63 3d 65 78 61 6d 70 6c 65 2c 64 63 3d 6f 72 67", "DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn\n")]
    [DataRow(LdapDialect.WinLdap, "63 6e 3d 61 02 62", "DN:: Y249YQJi\n")]
    [DataRow(LdapDialect.OpenLdap, "63 6e 3d 61 02 62", "DN:: Y249YQJi\n")]
    [DataRow(LdapDialect.WinLdap, "20 63 6e 3d 61", "DN:: IGNuPWE=\n")]
    [DataRow(LdapDialect.OpenLdap, "20 63 6e 3d 61", "DN:: IGNuPWE=\n")]
    [DataRow(LdapDialect.WinLdap, "63 6e 3d 61 2c 64 63 3d 62", "DN: cn=a,dc=b\n")]
    [DataRow(LdapDialect.OpenLdap, "63 6e 3d 61 2c 64 63 3d 62", "DN: cn=a,dc=b\n")]
    [DataRow(LdapDialect.WinLdap, "", "DN: \n")]
    [DataRow(LdapDialect.OpenLdap, "", "DN:\n")]
    public void Format_Dn_IsBase64WhenItIsNotPlainPrintableAscii(LdapDialect dialect, string dnBytes, string expectedDnLine)
    {
        Diagnostics.Arrange("dialect", dialect);
        Diagnostics.Arrange("DN bytes", dnBytes);
        var entry = new LdapSearchEntry(Hex.Bytes(dnBytes), []);

        byte[] text = [.. LdapEntryFormatter.FormatPieces(dialect, entry).SelectMany(piece => piece)];

        string actualDnLine = Encoding.Latin1.GetString(text).Split('\n')[0] + "\n";
        Diagnostics.Act("DN line", actualDnLine);
        Diagnostics.Assert("DN line", expectedDnLine, actualDnLine);
        Assert.AreEqual(expectedDnLine, actualDnLine);
    }
}
