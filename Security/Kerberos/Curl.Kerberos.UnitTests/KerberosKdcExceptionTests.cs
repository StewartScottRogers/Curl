namespace Curl.Kerberos;

/// <summary>Checks that <see cref="KerberosKdcException" /> names each KRB-ERROR code (RFC 4120 section 7.5.9) it knows and keeps the KDC's code and text.</summary>
[TestClass]
public sealed class KerberosKdcExceptionTests
{
    [TestMethod]
    [DataRow(6, KerberosKdcError.ClientPrincipalUnknown)]
    [DataRow(7, KerberosKdcError.ServerPrincipalUnknown)]
    [DataRow(14, KerberosKdcError.EncryptionTypeNotSupported)]
    [DataRow(18, KerberosKdcError.ClientRevoked)]
    [DataRow(23, KerberosKdcError.PasswordExpired)]
    [DataRow(24, KerberosKdcError.PreAuthenticationFailed)]
    [DataRow(25, KerberosKdcError.PreAuthenticationRequired)]
    [DataRow(32, KerberosKdcError.TicketExpired)]
    [DataRow(37, KerberosKdcError.ClockSkew)]
    [DataRow(60, KerberosKdcError.KdcRefused)]
    public void FromErrorMessage_ErrorCode_MapsToItsFailure(int code, KerberosKdcError expected)
    {
        KerberosErrorMessage message = KerberosErrorMessage.Decode(FakeKdc.Error(code));

        KerberosKdcException failure = KerberosKdcException.FromErrorMessage(message);

        Assert.AreEqual(expected, failure.Error);
        Assert.AreEqual(code, failure.KdcErrorCode);
        Assert.AreEqual($"error {code}", failure.KdcErrorText);
        Assert.AreEqual($"Kerberos ticket could not be got: {expected}.", failure.Message);
    }

    // MIT's minor message for KDC_ERR_S_PRINCIPAL_UNKNOWN names the server as service/host@REALM (STD-452).
    [TestMethod]
    public void FromErrorMessage_KdcRefusal_KeepsTheServerItNamesWithItsRealm()
    {
        KerberosErrorMessage message = new()
        {
            ServerTime = DateTimeOffset.UnixEpoch,
            ServerMicroseconds = 0,
            ErrorCode = 7,
            Realm = "TEST.LOCAL",
            ServerName = new KerberosPrincipalName(3, ["bogus", "web.test.local"]),
        };

        KerberosKdcException failure = KerberosKdcException.FromErrorMessage(message);

        Assert.AreEqual("bogus/web.test.local@TEST.LOCAL", failure.ServerPrincipal);
    }

    [TestMethod]
    public void Constructor_NoKdcRefusal_NamesNoServer()
    {
        KerberosKdcException failure = new(KerberosKdcError.NoKdc);

        Assert.IsNull(failure.ServerPrincipal);
    }
}
