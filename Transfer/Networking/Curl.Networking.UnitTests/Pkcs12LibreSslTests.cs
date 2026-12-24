using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7316, measured with the official curl 8.24.0 for Windows over HTTP/3: its LibreSSL reads a <c>--cert-type P12</c> file under
/// the ciphers of OpenSSL's legacy provider too, needs a MAC, and names each refusal in its own words.
/// </summary>
[TestClass]
public sealed class Pkcs12LibreSslTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Passphrase = OpenSslEncryptedKeys.Passphrase;

    private const string NotParsed = "could not parse PKCS12 file, check password, LibreSSL error ";

    private const string MacAbsent = NotParsed + "error:23FFF06C:PKCS12 routines:CRYPTO_internal:mac absent";

    private const string PassphraseBad = NotParsed + "error:23FFF071:PKCS12 routines:CRYPTO_internal:mac verify failure";

    private const string MacUnknown = NotParsed + "error:23FFF076:PKCS12 routines:CRYPTO_internal:unknown digest algorithm";

    private const string CipherUnsupported = NotParsed + "error:06FFF06B:digital envelope routines:CRYPTO_internal:unsupported cipher";

    private const string CipherParameterError = NotParsed + "error:06FFF07A:digital envelope routines:CRYPTO_internal:cipher parameter error";

    private const string ClientCertificateMissing =
        "could not load PKCS12 client certificate, LibreSSL error error:14FFF043:SSL routines:(UNKNOWN)SSL_internal:passed a null parameter";

    // Written for these tests by OpenSSL 3.5.9: openssl pkcs12 -export -legacy -keypbe <cipher> -certpbe <cipher>, with an EC P-256 key.
    private const string FileUnderIdeaCbc = """
        MIIEwAIBAzCCBIYGCSqGSIb3DQEHAaCCBHcEggRzMIIEbzCCAyQGCSqGSIb3DQEHBqCCAxUwggMRAgEAMIIDCgYJKoZIhvcNAQcBMFkG
        CSqGSIb3DQEFDTBMMDEGCSqGSIb3DQEFDDAkBBCSn4gWQWjtrsIGpOrA7T4UAgIIADAMBggqhkiG9w0CCQUAMBcGCysGAQQBgTwHAQEC
        BAg2g7g7MnbMwYCCAqCQub9gtw2Eh26ztzE1tXZyrHn3JLbkbLKll7yzXwrR38zNkEKXaCyN+kTlS3GEaP+UPNZ63a50cZoGyVk30y2a
        +mXmjpMCarou9Ch19DztuFtZv94Yg33iAe5bvQWFjEMzTz7xKUeKldzWWkT22pYNJ4qH6hVkJLFhRnbhU2dIDmBBW2cAd9ilSSo0jazP
        HvDWMgYAdBLwPFbbmkIni1TyljQq8qjI5qwpglv8mptd/Jh8L8RQMApykpx5e3c9fTlPxc6KImoFXu+SeGjJ7nBk3abR8uqK/mVb7Nue
        +mTkGbt5logT2mYbtp4CCOof+SH9Xo3P7wSFyxfDajqGC/Wg5de+LBolbhEMCYGMA1tdn8xk7VAOVhky6sPRpXgQbg31HNR/HczGf4An
        kW1PeNoZKmcaFXh72QSpYRVZH2YA9ooTIFLwEwS6e/6q5wAtJn0z5bxyg3hP5kiGo2KM28SB9tNyA84bKu6MLnFZE5fc/voPlBpNZj36
        1Lou11VRulECI2v303nnvD3frpdA1WdFmdcppwpgbbwJlOfbsO1lLDN3W4DKNZdEuspUnIjWy7smYaH+LA4wXv4YhKBHILpdGxZ5mZdf
        L6lMBF1aamfEEnBB3Tt2xSnrhZUhF5istYCk9FzUulLkB16dyvFrr+YhOXQNM9DIjqc4FqiFg53RkK3N16NC3lJedVSrcRPLc4bSuECk
        W/JUZ0KjbbSD3mnPykpj4W/1Blj3M5MkjwQ57lE5rpnkWjofDTF4F6iG6IVc9kCi+b45EY1IN7zclQoG8fSLjl9Gafg+6d/h3b3hAEzF
        Er9bvm1XQXqGb2KBU8CKG7azfyhiW5bV57HYRN5bDWw6vBGqaQxEmBoo+BemhHTfJekxj/ceiBrFilHDgfMwggFDBgkqhkiG9w0BBwGg
        ggE0BIIBMDCCASwwggEoBgsqhkiG9w0BDAoBAqCB8TCB7jBZBgkqhkiG9w0BBQ0wTDAxBgkqhkiG9w0BBQwwJAQQfHUaUeNRT+gahxfq
        muHqoAICCAAwDAYIKoZIhvcNAgkFADAXBgsrBgEEAYE8BwEBAgQIqSWNzsG9YfgEgZB8UlenJMPCSFaMdJqYKTlqck8v0b0aDXRF7fJL
        hnhJL2hnzcbidtJte/pCSOzxzLKrpmeoUW8nwcq0WV68OMPPjTafsZFe+ajfUfG8IfDza6T8B7kfgQP5UWrZMO8xmxPPZMuG6eIIOXEf
        hLpTsfOa5wCQ8OvygftzUJanSP+8NyLFi+KUAIXaProPmAfepmMxJTAjBgkqhkiG9w0BCRUxFgQUTWEZvR8HWGLgQcmQI0r8nQ/byYkw
        MTAhMAkGBSsOAwIaBQAEFLaVXft4V0Gj+MH38ximDTOc+WuBBAjdPmu3AlrtNgICCAA=
        """;

    private const string FileUnderBfCbc = """
        MIIEvAIBAzCCBIIGCSqGSIb3DQEHAaCCBHMEggRvMIIEazCCAyIGCSqGSIb3DQEHBqCCAxMwggMPAgEAMIIDCAYJKoZIhvcNAQcBMFcG
        CSqGSIb3DQEFDTBKMDEGCSqGSIb3DQEFDDAkBBB0oAYESBdk4+8ku6L9KluzAgIIADAMBggqhkiG9w0CCQUAMBUGCSsGAQQBl1UBAgQI
        GDTJjmVMxEGAggKgpYzJTTC7LGhi7Luyp7U+ov6VP11iKJTD58KubHz9P5HTtCsk3ORh499tRY9P7vjR/xeXUK8yfxQ2lewjavJbyqve
        JYqBIKIdv2fQMa0cNWKLK6P68kYDqqf3oJR1y6INWgi8cJdYMYMXB4aF/HGcphgj9Kf4JWot1g+ljMHa3dfYsvNo5jv2Pg/pcKQrhEwh
        LnUae5VXM1izaYVHSokF5V5gINRQHTDWM3mcfswvP2g34+Le08ZF102D5qDy6okpjJG1XJ7AiGNisa7qBYykgJWWgQBc25alL0wtyoSt
        A3WKmmeI8/b3po0+o4qS4lan8cg6+4EoZZ4WWIH0rlV6SHUNz8+IvRrSS5haxjIASjNWl03XcB5hDvgq1x5evkIpba5lOLYOrGoHqewF
        bvWRY7vGwC2kFRJAU10Ot9hMvnMTEsYuhMPiWN8opHzcPWntR9hp1NfraBN8uROKq13xMW2jDhoxT6GJ4NBzCf4fLkOtPmmUeFBuee7Q
        mZRYLlPFoDGHtZRHhs51L3PusUrj2EjdGwWiDY/Ur3VkrYBI1UkjOf/4f6oauIEyFdg4DV/h4zBJmj7nnoU5rFu+TY0JZrCjDrqqEFOT
        54To5iSNjkVOXt2IUp622knr96l32nB4uP3yrQwyaCtoHDKmxRTuPH+SWMzFbQ4cXNMsLUwH1TijsXo5mT5/VPF5mSimnV7KlsXqDbgf
        ZEE6cuoYRbJK2zoOqJ5W2BaAP71Tgf2rNk/LinRhRR72XcpAL3xcP4wKgkMdN4wMXKbEV9Pp1Q4UZtjUOi9CS07dL/qGJH6FMtMb63bj
        0s5FRplcg7R/YyVxv0PLICMtzLgf/EECZW/141DuKsQQ84ilrE+pebUoKT0xSBHI+oaPJxAUO9Amn2hZMIIBQQYJKoZIhvcNAQcBoIIB
        MgSCAS4wggEqMIIBJgYLKoZIhvcNAQwKAQKgge8wgewwVwYJKoZIhvcNAQUNMEowMQYJKoZIhvcNAQUMMCQEENRzm/81E2WPdPrDjhTy
        oRACAggAMAwGCCqGSIb3DQIJBQAwFQYJKwYBBAGXVQECBAgt414ZOFutHQSBkN2qzhEM4ebJ6gQ5BoT3HZQomjT+SedEqNa/STaWj4tF
        7SyQblnK+0/WFLjLN0AACXm19EI17TkiDPhnXH3LYSXPCjwXc50Nd6IAopmMsR9hGtwug7DFTVPlU9+uC1Mz5zSyizvrC9cOEzozmiQn
        L0IZYdHyU85cTYMLPEzHm6MDixx0kgzb4gudJYwADmHM+jElMCMGCSqGSIb3DQEJFTEWBBRNYRm9HwdYYuBByZAjSvydD9vJiTAxMCEw
        CQYFKw4DAhoFAAQUFahxK6L9gjdHqBeUmJ+YGyKyBCEECPnPMLYaIVQFAgIIAA==
        """;

    private const string FileUnderPbeSha1Rc4128 = """
        MIIENgIBAzCCA/wGCSqGSIb3DQEHAaCCA+0EggPpMIID5TCCAuIGCSqGSIb3DQEHBqCCAtMwggLPAgEAMIICyAYJKoZIhvcNAQcBMBwG
        CiqGSIb3DQEMAQEwDgQIvI2hGujvVrUCAggAgIICm0GVYR/u+9Nl9c6mDo+Lb6EvwcMatQCIIMZOMktLzdRidWbx6M0TBQHTLpt0091y
        E1SXshfy/rdeXHL62pXC7mZYAHTncBrmLmKWW1whJE1jNgz8CCJnKq4Ojq8rzRPUpUYOqwXa12w45rXF5zrVMHNLaPxDMMMbB4RLQxgQ
        GEt6OXHamaLtgEFUs9RXl/VGJTdGY/GL0/QsoEmgDtT1vx5iH5CcjSSTIFMuGpiXWxNOzgnGG28CRTNlZlN+zawevK3FFakbExTbQiZ0
        AfiC8OIFJFFDopP6jaumQsm2USGCTP5u9tup+voLdDBqMYSE+bpbasVFO9EnYpU1PT26YCLju2pyntgVxrujIdMLIJkpKMeUxt+fsKU/
        8pGWQbnAwrw4ba0tVdhu0v5nwHs244Eub0VpECZvvzmn3PkCbhj0VkecTC5FIE5lblC5w5OSHAWVYbgTORwdd6j9bNZbJnUGK37ttnho
        baktVD1c+YDspgLKntM/xMEVs3YPhRP15S7TOzDZoRRjk5+HU7q0MjA8Y2JGLeuGXQQnybNedOjESNzJy0xeU6ngUxyGEeI6NfCHGOGm
        LrnFPHgduQi3biVH3L/maHO8Lmj414J7pOIz+VzqLB1fEsc11QeJ2JdYPlCAey2xjxY3oHlju4KXt3kAESpWBKf9+xsJBWwwKlzN2Wo1
        icfH9CwZXZg8hI1CWPYF8QR/FlYx2+XoqZSlso9JPVH3c2X1JrvDtKby1K9MpjsY88mBkCmvhGXOaLEnLK+c8xgaeEtSvwkq7t0DZ1K1
        Az1HBpJp/I3OLv4NGh24E8mlzCir7+1WqY2lmQiIbgiANQ3UDzg1zX0gxpudlGAabQGECdLkZx9BzJ9xAtpQ0Ux6WT6FOWeNUE0wgfwG
        CSqGSIb3DQEHAaCB7gSB6zCB6DCB5QYLKoZIhvcNAQwKAQKgga4wgaswHAYKKoZIhvcNAQwBATAOBAjMauQj35XpXAICCAAEgYq4GB4L
        EGuwepiWGy6y9WKLPnt80Kl2XLyqU88par+vnUDptqhAlX7uNvvm4292KOQoAkqbsmC5Fyeq1d42K6eD/s+uMXl4AlV7wzKDMcYuvyBf
        V+khnuCyGxLnV7iis+nIvjIw0avLVZEgAC10KW1WxJtZcVTzRiiWQFR16WZp/4XKKQpcAcQpzwIxJTAjBgkqhkiG9w0BCRUxFgQUTWEZ
        vR8HWGLgQcmQI0r8nQ/byYkwMTAhMAkGBSsOAwIaBQAEFFvI8+ualINxWGjAZQ9rO77igJGyBAi2lk/LFdONKQICCAA=
        """;

    private const string FileUnderPbeMd5Des = """
        MIIEQAIBAzCCBAYGCSqGSIb3DQEHAaCCA/cEggPzMIID7zCCAuYGCSqGSIb3DQEHBqCCAtcwggLTAgEAMIICzAYJKoZIhvcNAQcBMBsG
        CSqGSIb3DQEFAzAOBAium3ZnOXUb/gICCACAggKg0k9OMiBZgIuGnHXS4MZnFhEAWw0AfTofc3t9lCtUco1oyObzVwqVG1mDXCDu71Gd
        U3URqOWnirPhDxIeNg02oMCEKSDYDWXtqwrgsWpLcqiTHPJ2PfQu8YCHtZau8XctDCfxY6JLmzVElADkcBibD53TPd9EIkRogUI4MICX
        pqa2nmfXVvWwCXqqTV9RDOLF/Gx3ed13PM6pyJ80ZM4kbX+hmKzs27rwKHhofIxHnF/y4BD6Sk2/15zAq1c0U5vvWZ5CiNRLdZ1gb/br
        9/Hv/WzD4cCQNTCjk1H2b5heail6rTZXwIKSqUTcQ2SyH/VFByIBXCn/6V8hWL6vT3KVEa23EkxvoCmAauxb1624//luyzbqnB8Z0QTA
        /vUsEDdGFd0umBbaHBFIPKHvEvPj1BW47hNl3oq/9hJbvVeIqWb2kvDQFm3nD1xusmadQqWH5EJeTzUQTHM17j//iy1LAGXtCwx9wCcR
        GXeuKPA2wEswnEJ3IdLjo5edOCqfpksvx+4bg5mXdCsE1FGTBNvpjrkibTANEbMR4MId1sU3i3c2i4yMFdfo4XMFjKWMmEIV3VQiCxr3
        n51SphvDGtXuI91r07+/LIIFjbMtL+0fGsghZkHSKQvXBR8/cvl0jgZWeVSwm0jHihhJhaCdW3VUAn4mlawPvUjav/E+MdlAHJuWLEXa
        PavODBENBDg5+zK3Nzm5DSlmv0sHFmqUof5jNBrSrRHD1i9MqVp14KnTtUZJCHvHko1ZjiSYOrlwCzsUT3lNMrhU9J8rV9+cKmkjWeHF
        6nLBa9k+IYCRGswFP44cy7EhgVO+0FGvfURhkNcXi/jC9e8hobIr455UT3zrGG9GHPgcKoM4pzOj+QGLUBnNOcIo8BL6pAnCGP07Zo43
        MIIBAQYJKoZIhvcNAQcBoIHzBIHwMIHtMIHqBgsqhkiG9w0BDAoBAqCBszCBsDAbBgkqhkiG9w0BBQMwDgQIZTV7lP/6UdkCAggABIGQ
        xvth0mLPEQmm5GAPdIpQdyJUWSQgxGKT7PmRFbwIDXTuvnnG60orbmjuDJczSulT0GhsPOdZu3HQHtnCvZKsj/Xn3YRmIKRDZMFzKydT
        cMpNhNhHs+Mq/Akklp8BX5rYqqsQKr4FjMxFp0xRVgWSrDZbilGSUW8IvOKWZa/tNOmizSUYpzZur56F80k1fe8jMSUwIwYJKoZIhvcN
        AQkVMRYEFE1hGb0fB1hi4EHJkCNK/J0P28mJMDEwITAJBgUrDgMCGgUABBRnRvdZAHkh8PqZnFKPV7BdPSncYgQIEHrDOz0IOjcCAggA
        """;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedKeys.OfLegacyProvider), typeof(OpenSslEncryptedKeys))]
    public void AKeyUnderALegacyScheme_IsDecryptedOnlyWhenAskedFor(string scheme, string key)
    {
        Diagnostics.Arrange("scheme", scheme);
        byte[] encrypted = Convert.FromBase64String(key);

        Assert.AreEqual(OpenSslEncryptedKeys.PrivateKeyInfo, DecryptedOrNothing(encrypted, Passphrase, withLegacySchemes: true));
        Assert.AreNotEqual(OpenSslEncryptedKeys.PrivateKeyInfo, DecryptedOrNothing(encrypted, "wrong", withLegacySchemes: true));
        Assert.AreEqual(string.Empty, DecryptedOrNothing(encrypted, Passphrase, withLegacySchemes: false));
        for (var length = 0; length < encrypted.Length; length++)
        {
            Assert.AreEqual(string.Empty, DecryptedOrNothing(encrypted[..length], Passphrase, withLegacySchemes: true), $"{length} bytes");
        }
    }

    [TestMethod]
    [DataRow(159)]
    [DataRow(0)]
    public void AnRc2KeyOfAnUnknownLength_IsRefused(int version)
    {
        var parameters = Sequence(Encode(writer => writer.WriteInteger(version)), OctetString(new byte[8]));
        byte[] encrypted = Sequence(Pbes2("1.2.840.113549.3.2", parameters), OctetString(new byte[16]));

        Assert.ThrowsExactly<CryptographicException>(() => EncryptedPrivateKeyInfoDecryption.Decrypt(encrypted, Passphrase, withLegacySchemes: true));
    }

    [TestMethod]
    [DataRow(FileUnderIdeaCbc)]
    [DataRow(FileUnderBfCbc)]
    [DataRow(FileUnderPbeSha1Rc4128)]
    [DataRow(FileUnderPbeMd5Des)]
    public void AFileUnderALegacyScheme_IsLoadedWithItsPassphraseAlone(string file)
    {
        byte[] contents = Convert.FromBase64String(file);

        AssertLoaded(contents, Passphrase);
        AssertFailed(PassphraseBad, contents, "wrong");
        AssertFailed(PassphraseBad, contents, null);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void AnUnencryptedFile_IsLoadedWhenItsMacIsOfTheEmptyPassphrase(string? passphrase)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertLoaded(WithMac(string.Empty, Safe(CertificateBag(certificate)), Safe(KeyBag(key.ExportPkcs8PrivateKey()))), passphrase);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(Passphrase)]
    public void AFileWithoutAMac_IsExit58WhateverThePassphrase(string? passphrase)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertFailed(MacAbsent, FileOf(Safe(CertificateBag(certificate)), Safe(KeyBag(key.ExportPkcs8PrivateKey()))), passphrase);
    }

    [TestMethod]
    [DataRow("1234")]
    [DataRow("wrong")]
    public void AFileWithAPbmac1_IsExit58WhateverThePassphrase(string passphrase) =>
        AssertFailed(MacUnknown, Convert.FromBase64String(Pkcs12Pbmac1Files.ValidSha256), passphrase);

    [TestMethod]
    [DataRow("1.2.410.200046.1.1.2", CipherUnsupported)]
    [DataRow("1.2.410.200046.1.1.11", CipherUnsupported)]
    [DataRow("0.3.4401.5.3.1.9.49", CipherUnsupported)]
    [DataRow("2.16.840.1.101.3.4.1.48", CipherUnsupported)]
    [DataRow("1.2.410.200004.1.4", CipherUnsupported)]
    [DataRow("1.2.156.10197.1.104.7", CipherParameterError)]
    public void AFileUnderACipherLibreSslDoesNotTake_IsExit58OnceThePassphraseIsRight(string cipher, string message)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] algorithm = Pbes2(cipher, OctetString(new byte[16]));
        byte[] underItsCertificates = WithMac(Passphrase, UnopenableSafe(algorithm), Safe(KeyBag(key.ExportPkcs8PrivateKey())));

        AssertFailed(message, underItsCertificates, Passphrase);
        AssertFailed(message, WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(UnopenableKeyBag(algorithm))), Passphrase);
        AssertFailed(PassphraseBad, underItsCertificates, "wrong");
    }

    [TestMethod]
    public void AFileWithoutAKeyOrACertificateOfIt_IsExit58()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertFailed(ClientCertificateMissing, WithMac(Passphrase, Safe(CertificateBag(certificate))), Passphrase);
        AssertFailed(ClientCertificateMissing, WithMac(Passphrase, Safe(KeyBag(key.ExportPkcs8PrivateKey()))), Passphrase);
        AssertFailed(ClientCertificateMissing, WithMac(string.Empty, Safe(CertificateBag(certificate))), null);
    }

    // Windows' own import ends the process for such a key. The reason curl prints under -v is not matched, so it is not pinned (ADR-1932).
    [TestMethod]
    public void AKeyThePassphraseDoesNotDecryptThoughTheMacIsRight_IsExit58()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] algorithm = Pbes2("2.16.840.1.101.3.4.1.2", OctetString(new byte[16]));

        var (loaded, failure) = Load(WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(UnopenableKeyBag(algorithm))), Passphrase);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
    }

    private void AssertLoaded(byte[] contents, string? passphrase)
    {
        var (loaded, failure) = Load(contents, passphrase);

        using (loaded)
        {
            Diagnostics.Assert("message", null, failure?.ErrorMessage);
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    private void AssertFailed(string message, byte[] contents, string? passphrase)
    {
        var (loaded, failure) = Load(contents, passphrase);

        Diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(byte[] contents, string? passphrase) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase),
            securityLevel: 0,
            ClientCertificateLibrary.LibreSsl);

    private static string DecryptedOrNothing(byte[] encrypted, string passphrase, bool withLegacySchemes)
    {
        try
        {
            return Convert.ToHexString(EncryptedPrivateKeyInfoDecryption.Decrypt(encrypted, passphrase, withLegacySchemes));
        }
        catch (CryptographicException)
        {
            return string.Empty;
        }
    }

    // PBES2 with PBKDF2, HMAC-SHA-1 and one iteration.
    private static byte[] Pbes2(string cipher, byte[] parameters) => Sequence(
        ObjectIdentifier("1.2.840.113549.1.5.13"),
        Sequence(
            Sequence(ObjectIdentifier("1.2.840.113549.1.5.12"), Sequence(OctetString(new byte[8]), Encode(writer => writer.WriteInteger(1)))),
            Sequence(ObjectIdentifier(cipher), parameters)));
}
