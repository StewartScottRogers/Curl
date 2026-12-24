using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7308, measured with curl 8.24.0's Windows build (LibreSSL) over HTTP/3: a client certificate whose key is not RSA, RSASSA-PSS or
/// EC is exit 58, before the key is read. curl's OpenSSL build loads them all.
/// </summary>
[TestClass]
public sealed class LibreSslClientCertificateKeyTypeTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string RsaPss = "1.2.840.113549.1.1.10";

    private const string Ec = "1.2.840.10045.2.1";

    private const string Dsa = "1.2.840.10040.4.1";

    private const string Ed25519 = "1.3.101.112";

    private const string Ed448 = "1.3.101.113";

    private const string MlDsa44 = "2.16.840.1.101.3.4.3.17";

    private const string UnknownType = "LibreSSL error error:14FFF0F7:SSL routines:(UNKNOWN)SSL_internal:unknown certificate type";

    private const string UnsupportedAlgorithm = "LibreSSL error error:06FFF09C:digital envelope routines:CRYPTO_internal:unsupported algorithm";

    private const string Hint = ", (no key found, wrong passphrase, or wrong file format?)";

    // Written for this test by OpenSSL 3.5.9: openssl pkcs12 -export. The passphrase is secret.
    private const string Ed25519File = """
        MIIEVgIBAzCCBAwGCSqGSIb3DQEHAaCCA/0EggP5MIID9TCCAvoGCSqGSIb3DQEHBqCCAuswggLnAgEAMIIC4AYJKoZIhvcNAQcBMF8G
        CSqGSIb3DQEFDTBSMDEGCSqGSIb3DQEFDDAkBBBzjjLsi847gR+RfseM59HEAgIIADAMBggqhkiG9w0CCQUAMB0GCWCGSAFlAwQBKgQQ
        wy+ltuJprRe8QJJONegW/YCCAnCDZIGhkiXJHy3Rj/f6iPQmZfQEk6V0D5kww29uCk3Wue7xv4huLd1xJpE9cYDoWC/HaCEE8JFoz3BC
        Br4MxwOjkDUELUVr2YXhbM6PyL2gpgo9aWAxTFiyr/DZSuMcux25aMDIc/mLNIFq2he4wousPOlg5aTFusOA47zFItkm0BGa1dcD7kdM
        ZgLlqP75At+5X6TpGUJSmYEaaASL6YQ+JqKmJoAOGyHflNIAvL0gueARR1OsauaPTj7e9j0c+NnipLvwitZlJCbsbGHvwFcxDwggdumu
        GZmUmBXDHv3Y6JLRlA/eZ9glKd/sgSwP4DdcOn+1k0+FgsmqjrOyfd9xgF2pWFs40gasLWmhtH9G63JAM7nB3bXrOAj4bJQ4s6+qjkPC
        Aov8K7ikK7qCEO/XWU2bf0zfHMMQVrHF2HFzPqX7t1HN/0J7oCzK8S/17UEosFz0jZZ1xju8AjnTYYZDHwbVo9QizyFpQF9cq9n7PfA1
        +F0GoQU2HDpYJ865xOnTkG7CHBhPRyJ4XjBvR69dxGdYRoV6FlZrDZlrK+KnCnYWL53LBEvTReDD+WRvwEAwYy4TP2LojVKQwDqqPokm
        ea/SUaptvoaxqPrZ/Z21m+ELcfHt45w+xdlOAh/uXNn1gX3GVV2KSWzwTdNDGcjW5LqT4g5z9yMcsjCbD+11BKyM4Bz9d1uTxpF9G9F8
        CSxht33Pwblk9lWjV6Tqq592sgsG1mOjHsHF76m4k9Mhmc1Ca6iLBzEGlYojWWmUQ1V0s5s+ISwqSd47ECZbRHSxjmiIEycFbHlUilbg
        +ecV/levNfyjXhMSbfmVakJiJnAwgfQGCSqGSIb3DQEHAaCB5gSB4zCB4DCB3QYLKoZIhvcNAQwKAQKggaYwgaMwXwYJKoZIhvcNAQUN
        MFIwMQYJKoZIhvcNAQUMMCQEEGhgk4tEJ0BrSOjP2qKfQD0CAggAMAwGCCqGSIb3DQIJBQAwHQYJYIZIAWUDBAEqBBAD0W8ei0DoKl/Y
        jYimSCQrBED9iGjBTHPei5mWRAZiGFwoHkzQxn9ALdkOG06ZLfTVpJl0N9NiI8S01e11cv2/PAPhAiEsaO7aGvsOqkbQRh1GMSUwIwYJ
        KoZIhvcNAQkVMRYEFFtyzvJ2LVbS4iRYs5w+fCR8CMaJMEEwMTANBglghkgBZQMEAgEFAAQg+ylh4HE19Yb5CR5F6mTTLlrEiUVmClG7
        jQrGRh4QPeMECPmnbogljF2oAgIIAA==
        """;

    private const string Ed448File = """
        MIIEhwIBAzCCBD0GCSqGSIb3DQEHAaCCBC4EggQqMIIEJjCCAxoGCSqGSIb3DQEHBqCCAwswggMHAgEAMIIDAAYJKoZIhvcNAQcBMF8G
        CSqGSIb3DQEFDTBSMDEGCSqGSIb3DQEFDDAkBBBEa1EgRk/QZZ3/qebfVwejAgIIADAMBggqhkiG9w0CCQUAMB0GCWCGSAFlAwQBKgQQ
        A3Z2zJkslhZj6qE1s94gaoCCApDFoIH9gxjw5m9DmNvsuUihApINqoaAop8F+sU6EkOV2RbZb+5TmMadF/AtFmrN15llq2bbd3PZK+iX
        Jp2+8zhWNZSSEwYSw114EPyQZEODr5qs4CqIsCMhgs5rCRRSPXSEN8IBulcPHvNOIcKjKaKeaDtilB9sGwSxUlWeYt8fJS/6eZnBrlWR
        csgWP/cA51tfRaGRHmLYLppRB8BstzV6g6mqwVsweRIDy7QJZMdIMlKHRSCbRhkXnjCndyyU1wDfOIcl4u9M731IV9boiVVNXA0V3tXH
        ptyQhwT0sqDQEkZmGNqJwsSEgOZVypQU0jSYi+JGLSMhDr7pK0pZPz9cL3IWSUU9HKgcEt8dE4ZMF+qlzhFK6zKGob3M4o9y2G7lna7M
        MicC4ykZiC8TkyHir/bnilnDP8N+MjghNJtXJ1zrRTV3bYMTiGRlq5QK6S0PgUnX/17Na7SJ/1RZmCi/7SHcXbw4jCqCXO0yfmNQ11GE
        lABtuBOEcC66gR3xXaHZuNfjvtVTrO56marlYY+IH+vWvqX5qBCiVHJeitq9vDlcJOj2b6JJU7AUclUHVTuzsk33sf+gM1oN1UXjfJNX
        CsVJPhdU+cwDnJmCvvirvwTXSXdSE8LD1Ud59C4+S1hUerm5NqFVC1DO7v6bSEKFPa4V67nJemr98pJ3SplD3S0pbyWqVmngCLI3OyzS
        ryYX5AAx5mBSlgNXvH+As57osKcH3pSaFymUWwkghARaKqNudggIaMIX8/0Ls1Gr5Kwhs2Q5WHsbat7VY4vdTVnCHzJLUUe5gvGgiHWG
        Q8Jx26tVcnIzFj5+sB51+kNsTy2q9lT/bymUcdtZhH7W9UGBP1+tCOE3NiphitkYytpbBDCCAQQGCSqGSIb3DQEHAaCB9gSB8zCB8DCB
        7QYLKoZIhvcNAQwKAQKggbYwgbMwXwYJKoZIhvcNAQUNMFIwMQYJKoZIhvcNAQUMMCQEEKvROcN6CckcRKzU3ZfLIXkCAggAMAwGCCqG
        SIb3DQIJBQAwHQYJYIZIAWUDBAEqBBCyDeWyvpRS4zvyx2OeqVR1BFBUayjhWX5JyaYNwZWpOQ1bbr/82bVQ7QFEazdJlh5gCb4s+gSl
        1bSYjwrdXYwLBKdGm7VQzWT4VeRIsPPblb5fbP7eH7nIuNOYx0T5xvB5MDElMCMGCSqGSIb3DQEJFTEWBBTPf/Kb2BW2ZA3YW7T9quZA
        HXc/4jBBMDEwDQYJYIZIAWUDBAIBBQAEIEeWlCWdfb9rmaViRAXHV5xn548D6WyPQRYycSGFjqTLBAgBoycFbJhBbwICCAA=
        """;

    private const string DsaFile = """
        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
        """;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Ed25519, UnknownType)]
    [DataRow(Dsa, UnknownType)]
    [DataRow(Ed448, UnsupportedAlgorithm)]
    [DataRow(MlDsa44, UnsupportedAlgorithm)]
    public void APemOrDerCertificateOfATypeItDoesNotSignWith_IsExit58BeforeTheKeyIsRead(string keyAlgorithm, string error)
    {
        using var certificate = CertificateFor(keyAlgorithm, [1, 2, 3]);
        byte[] pem = Encoding.ASCII.GetBytes(certificate.ExportCertificatePem());

        AssertFailed($"could not load PEM client certificate from (memory blob), {error}{Hint}", Load(pem, "PEM"));
        AssertFailed($"could not load ASN1 client certificate from (memory blob), {error}{Hint}", Load(certificate.RawData, "DER"));
        AssertReachesTheKey(Load(pem, "PEM", ClientCertificateLibrary.OpenSsl));
        AssertReachesTheKey(Load(certificate.RawData, "DER", ClientCertificateLibrary.OpenSsl));
    }

    [TestMethod]
    [DataRow(Rsa)]
    [DataRow(RsaPss)]
    [DataRow(Ec)]
    public void ACertificateOfATypeItSignsWith_IsTaken(string keyAlgorithm)
    {
        using var certificate = CertificateFor(keyAlgorithm, [1, 2, 3]);

        AssertReachesTheKey(Load(Encoding.ASCII.GetBytes(certificate.ExportCertificatePem()), "PEM"));
        AssertReachesTheKey(Load(certificate.RawData, "DER"));
    }

    // One sent after the client's need only be of an algorithm it knows.
    [TestMethod]
    [DataRow(Rsa, Ed25519, null)]
    [DataRow(Rsa, Dsa, null)]
    [DataRow(Rsa, Ec, null)]
    [DataRow(Rsa, Ed448, UnsupportedAlgorithm)]
    [DataRow(Rsa, MlDsa44, UnsupportedAlgorithm)]
    [DataRow(Ed25519, Rsa, UnknownType)]
    [DataRow(Ed25519, Ed448, UnknownType)]
    public void TheCertificatesOfAPemFile_AreJudgedInTurn(string first, string second, string? error)
    {
        using var certificate = CertificateFor(first, [1, 2, 3]);
        using var further = CertificateFor(second, [1, 2, 3]);
        var result = Load(Encoding.ASCII.GetBytes(certificate.ExportCertificatePem() + "\n" + further.ExportCertificatePem()), "PEM");

        if (error is null)
        {
            AssertReachesTheKey(result);
        }
        else
        {
            AssertFailed($"could not load PEM client certificate from (memory blob), {error}{Hint}", result);
        }
    }

    [TestMethod]
    [DataRow(Ed25519File, "could not load PKCS12 client certificate, " + UnknownType)]
    [DataRow(DsaFile, "could not load PKCS12 client certificate, " + UnknownType)]
    [DataRow(Ed448File, "could not parse PKCS12 file, check password, " + UnsupportedAlgorithm)]
    public void APkcs12FileOfATypeItDoesNotSignWith_IsExit58(string file, string message)
    {
        byte[] contents = Convert.FromBase64String(file);

        AssertFailed(message, Load(contents, "P12"));
        Assert.Contains("mac verify failure", Load(contents, "P12", passphrase: "wrong").Failure!.ErrorMessage!);
    }

    [TestMethod]
    [DataRow(Ed25519File)]
    [DataRow(Ed448File)]
    public void OnOpenSsl_APkcs12FileOfSuchAType_IsLoaded(string file)
    {
        var (loaded, failure) = Load(Convert.FromBase64String(file), "P12", ClientCertificateLibrary.OpenSsl);
        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsNotNull(loaded);
        }
    }

    private void AssertFailed(string message, (X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        Diagnostics.Assert("message", message, result.Failure?.ErrorMessage);
        Assert.IsNull(result.Certificate);
        Assert.AreEqual(CurlExitCode.SslCertProblem, result.Failure!.ExitCode);
        Assert.AreEqual(message, result.Failure.ErrorMessage);
    }

    // The key given is none, so a certificate that is taken ends there.
    private static void AssertReachesTheKey((X509Certificate2? Certificate, ConnectResult? Failure) result) =>
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.Failure!.ExitCode, result.Failure.ErrorMessage);

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(byte[] certificate, string type, ClientCertificateLibrary library = ClientCertificateLibrary.LibreSsl, string passphrase = "secret") =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: certificate, CertificateType: type, PrivateKeyBlob: new byte[3], Passphrase: passphrase),
            securityLevel: 0,
            library);
}
