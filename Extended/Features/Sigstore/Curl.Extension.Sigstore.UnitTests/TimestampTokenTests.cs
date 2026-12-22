using System.Security.Cryptography;
using Shape = Curl.Extension.Sigstore.UnitTests.TimestampAuthorityFixture.Shape;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class TimestampTokenTests
{
    private static readonly byte[] Signature = [9, 8, 7];

    private static readonly DateTimeOffset SignedAt = SigstoreFixture.IssuedAt.AddMinutes(5);

    private readonly TimestampAuthorityFixture authority = new();

    [TestCleanup]
    public void CleanUp() => authority.Dispose();

    [TestMethod]
    [DataRow(TimestampAuthorityFixture.Sha256)]
    [DataRow(TimestampAuthorityFixture.Sha384)]
    [DataRow(TimestampAuthorityFixture.Sha512)]
    public void AuthenticatedTimeOf_ATokenOverTheSignature_GivesItsTime_Rfc3161(string hash)
    {
        Assert.AreEqual(SignedAt, TimeOf(new Shape { Digest = hash, Imprint = hash, SigningCertificateHash = hash }));
    }

    [TestMethod]
    [DataRow(1, DisplayName = "ESSCertID, SHA-1")]
    [DataRow(2, DisplayName = "ESSCertIDv2, SHA-256 by default")]
    public void AuthenticatedTimeOf_EitherSigningCertificateAttribute_GivesItsTime_Rfc5816(int version)
    {
        Assert.AreEqual(SignedAt, TimeOf(new Shape { SigningCertificateVersion = version }));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_OnlyTheAuthoritysRootIsTrusted_NeedsTheSigningCertificateInTheToken()
    {
        Assert.AreEqual(SignedAt, TimestampToken.AuthenticatedTimeOf(authority.Respond(Signature, new Shape { WithCertificates = true, WithCrls = true }), Signature, [authority.TrustedByRootOnly]));
        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(authority.Respond(Signature), Signature, [authority.TrustedByRootOnly]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_AnRsaAuthority_GivesItsTime()
    {
        using TimestampAuthorityFixture rsa = new(RSA.Create(2048));

        Assert.AreEqual(SignedAt, TimestampToken.AuthenticatedTimeOf(rsa.Respond(Signature), Signature, [rsa.Trusted]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ASigningCertificateWithAnotherKindOfKey_GivesNone()
    {
        using TimestampAuthorityFixture ed25519 = new(certifiedKey: new(new Oid("1.3.101.112"), null, new AsnEncodedData(new byte[32])));

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(ed25519.Respond(Signature), Signature, [ed25519.Trusted]));
    }

    [TestMethod]
    [DataRow(null, DisplayName = "no extended key usage")]
    [DataRow("1.3.6.1.5.5.7.3.3", DisplayName = "code signing")]
    public void AuthenticatedTimeOf_ACertificateNotForTimestamping_GivesNone_Rfc3161Section2_3(string? usage)
    {
        using TimestampAuthorityFixture other = new(usage: usage);

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(other.Respond(Signature), Signature, [other.Trusted]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_AnAuthorityThatIsNotTrusted_GivesNone()
    {
        using TimestampAuthorityFixture other = new();
        var response = authority.Respond(Signature, new Shape { WithCertificates = true });

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(response, Signature, [other.Trusted]));
        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(response, Signature, []));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ATimeOutsideTheAuthoritysPeriod_GivesNone_EvenBesideAnAuthorityWhosePeriodCoversIt()
    {
        var ended = authority.Trusted with { ValidFor = new(SignedAt.AddYears(-1), SignedAt.AddSeconds(-1)) };
        var endsThen = authority.Trusted with { ValidFor = new(SignedAt.AddYears(-1), SignedAt) };
        TrustedCertificateAuthority unrelated = new([], ValidityPeriod.Always);

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(authority.Respond(Signature), Signature, [ended, unrelated]));
        Assert.AreEqual(SignedAt, TimestampToken.AuthenticatedTimeOf(authority.Respond(Signature), Signature, [endsThen]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ATimeAfterTheSigningCertificateExpired_GivesNone()
    {
        Assert.IsNull(TimeOf(new Shape { Time = SigstoreFixture.IssuedAt.AddYears(4).AddDays(1) }));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ATokenOverOtherBytes_GivesNone()
    {
        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(authority.Respond([1]), Signature, [authority.Trusted]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ATamperedTime_GivesNone()
    {
        var response = authority.Respond(Signature);
        var year = response.AsSpan().IndexOf("20261001"u8);
        response[year + 3] = (byte)'5';

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(response, Signature, [authority.Trusted]));
    }

    [TestMethod]
    public void AuthenticatedTimeOf_ATamperedSignature_GivesNone()
    {
        var response = authority.Respond(Signature);
        response[^1] ^= 1;

        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(response, Signature, [authority.Trusted]));
    }

    [TestMethod]
    [DynamicData(nameof(MalformedShapes))]
    public void AuthenticatedTimeOf_ATokenThatIsNotWhatRfc3161Describes_GivesNone(string fault, object shape)
    {
        Assert.IsNull(TimeOf((Shape)shape), fault);
    }

    public static IEnumerable<object[]> MalformedShapes =>
    [
        ["not SignedData", new Shape { ContentInfoOid = "1.2.840.113549.1.7.1" }],
        ["not a TSTInfo", new Shape { EncapsulatedOid = "1.2.840.113549.1.7.1" }],
        ["a content type attribute for something else", new Shape { ContentTypeOid = "1.2.840.113549.1.7.1" }],
        ["a message digest attribute for something else", new Shape { ContentDigest = new byte[32] }],
        ["no signing certificate attribute", new Shape { SigningCertificateVersion = 0 }],
        ["no signed attributes", new Shape { WithSignedAttributes = false }],
        ["a SHA-1 imprint", new Shape { Imprint = "1.3.14.3.2.26" }],
        ["bytes after the response", new Shape { Trailing = [5, 0] }],
    ];

    [TestMethod]
    [DataRow("")]
    [DataRow("30053003020102", DisplayName = "a refusal without a token")]
    public void AuthenticatedTimeOf_NoToken_GivesNone(string response)
    {
        Assert.IsNull(TimestampToken.AuthenticatedTimeOf(Convert.FromHexString(response), Signature, [authority.Trusted]));
    }

    private DateTimeOffset? TimeOf(Shape shape) =>
        TimestampToken.AuthenticatedTimeOf(authority.Respond(Signature, shape), Signature, [authority.Trusted]);
}
