using System.Formats.Asn1;
using System.Security.Cryptography;
using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Checks what <see cref="OcspStapleVerifier" /> makes of an OCSP response written in BER that is not DER. Each outcome is the one
/// measured with curl 8.24.0 on OpenSSL and LibreSSL for <c>--cert-status</c>, and with the Schannel build of curl 8.23.0 for its
/// revocation check, where every status but good and revoked stands for "the revocation status is unknown" (ADR-1913).
/// </summary>
[TestClass]
public sealed class OcspBerResponseTests
{
    private const byte SequenceTag = 0x30;

    private const byte OctetStringTag = 0x04;

    private const byte BitStringTag = 0x03;

    private const byte Constructed = 0x20;

    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    // Where the values of an OCSPResponse are, and those of the BasicOCSPResponse in it: the position in each sequence on the way.
    private static readonly int[] Response = [];

    private static readonly int[] Octets = [1, 0, 1];

    private static readonly int[] Basic = [];

    private static readonly int[] SignatureAlgorithm = [1];

    private static readonly int[] Signature = [2];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    public static IEnumerable<object[]> PositionsInTheSignedData() =>
    [
        [new[] { 0 }, "the response data"],
        [new[] { 0, 0 }, "the responder ID"],
        [new[] { 0, 1 }, "producedAt"],
        [new[] { 0, 2 }, "the list of responses"],
        [new[] { 0, 2, 0 }, "the single response"],
        [new[] { 0, 2, 0, 0 }, "the CertID"],
        [new[] { 0, 2, 0, 0, 3 }, "the serial number"],
        [new[] { 0, 2, 0, 1 }, "the certificate status"],
        [new[] { 0, 2, 0, 2 }, "thisUpdate"],
        [new[] { 0, 2, 0, 3 }, "nextUpdate"],
    ];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALengthOutsideTheSignedDataMayBeWrittenAnyWay(bool forSchannel)
    {
        int[][] outer = [Response, [0], [1], [1, 0], [1, 0, 0], Octets];
        int[][] inner = [Basic, SignatureAlgorithm, Signature];

        foreach (int[] position in outer)
        {
            AssertBoth(forSchannel, OcspStapleStatus.Good, response => Change(response, position, WithLongLength));
        }

        foreach (int[] position in inner)
        {
            AssertBoth(forSchannel, OcspStapleStatus.Good, response => ChangeBasic(response, basic => Change(basic, position, WithLongLength)));
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnIndefiniteLengthOutsideTheSignedDataIsTaken(bool forSchannel)
    {
        int[][] outer = [Response, [1], [1, 0]];

        foreach (int[] position in outer)
        {
            AssertBoth(forSchannel, OcspStapleStatus.Good, response => Change(response, position, WithIndefiniteLength));
        }

        AssertBoth(forSchannel, OcspStapleStatus.Good, response => ChangeBasic(response, WithIndefiniteLength));
    }

    [TestMethod]
    public void AnIndefiniteLengthOfTheSignatureAlgorithmIsRefusedByTheSchannelBuildAlone()
    {
        static byte[] Change(byte[] response) => ChangeBasic(response, basic => OcspBerResponseTests.Change(basic, SignatureAlgorithm, WithIndefiniteLength));

        AssertBoth(forSchannel: false, OcspStapleStatus.Good, Change);
        AssertStatus(OcspStapleStatus.Malformed, OcspStapleStatus.Malformed, Change, forSchannel: true);
    }

    [TestMethod]
    public void AResponseSentInPartsIsRefusedByTheSchannelBuildAlone()
    {
        Func<byte[], byte[]>[] changes =
        [
            InParts,
            octets => WithIndefiniteLength(InParts(octets)),
            octets => Encode(OctetStringTag | Constructed, InParts(octets)),
        ];

        foreach (Func<byte[], byte[]> change in changes)
        {
            AssertBoth(forSchannel: false, OcspStapleStatus.Good, response => Change(response, Octets, change));
            AssertStatus(OcspStapleStatus.Malformed, OcspStapleStatus.Malformed, response => Change(response, Octets, change), forSchannel: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASignatureSentInPartsDoesNotVerify(bool forSchannel) =>
        AssertStatus(
            OcspStapleStatus.SignatureInvalid,
            OcspStapleStatus.SignatureInvalid,
            response => ChangeBasic(response, basic => Change(basic, Signature, SignatureInParts)),
            forSchannel);

    [TestMethod]
    [DynamicData(nameof(PositionsInTheSignedData))]
    public void ALengthInTheSignedData_IsCheckedAsDerForCertStatusAndAsSentForSchannel(int[] position, string field)
    {
        Diagnostics.Arrange("four-byte length of", field);
        byte[] SignedAsDer(byte[] response) => ChangeBasic(response, basic => Change(basic, position, WithLongLength));

        AssertBoth(forSchannel: false, OcspStapleStatus.Good, SignedAsDer);
        AssertStatus(OcspStapleStatus.SignatureInvalid, OcspStapleStatus.SignatureInvalid, SignedAsDer, forSchannel: true);
        AssertStatusSignedAsSent(OcspStapleStatus.SignatureInvalid, position, WithLongLength, forSchannel: false);
        AssertStatusSignedAsSent(OcspStapleStatus.Good, position, WithLongLength, forSchannel: true);
    }

    [TestMethod]
    public void AnIndefiniteLengthInTheSignedData_IsCheckedTheSameWay()
    {
        int[][] positions = [[0], [0, 2]];

        foreach (int[] position in positions)
        {
            AssertBoth(forSchannel: false, OcspStapleStatus.Good, response => ChangeBasic(response, basic => Change(basic, position, WithIndefiniteLength)));
            AssertStatusSignedAsSent(OcspStapleStatus.SignatureInvalid, position, WithIndefiniteLength, forSchannel: false);
            AssertStatusSignedAsSent(OcspStapleStatus.Good, position, WithIndefiniteLength, forSchannel: true);
        }
    }

    // curl on OpenSSL takes the one signed as sent; Curl does not (ADR-1913).
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AResponderNameThatIsNotDerNamesNoResponder(bool forSchannel)
    {
        int[] name = [0, 0, 0];

        AssertStatus(
            OcspStapleStatus.ResponderNotAuthorised,
            OcspStapleStatus.ResponderNotAuthorised,
            response => ChangeBasic(response, basic => Change(basic, name, WithLongLength)),
            forSchannel);
        AssertStatusSignedAsSent(OcspStapleStatus.ResponderNotAuthorised, name, WithLongLength, forSchannel);
    }

    // As LibreSSL and Schannel do; curl on OpenSSL takes the one signed as DER (ADR-1913).
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AStringInPartsInTheSignedDataIsMalformed(bool forSchannel)
    {
        int[] issuerNameHash = [0, 2, 0, 0, 1];

        AssertStatus(
            OcspStapleStatus.Malformed,
            OcspStapleStatus.Malformed,
            response => ChangeBasic(response, basic => Change(basic, issuerNameHash, InParts)),
            forSchannel);
        AssertStatusSignedAsSent(OcspStapleStatus.Malformed, issuerNameHash, InParts, forSchannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AResponderKeyHashMayHaveALongLengthButNotBeInParts(bool forSchannel)
    {
        using OcspTestPki pki = new();
        byte[] keyHash = SHA1.HashData(OcspCertificateFields.Read(pki.Ca.RawData).PublicKey.KeyBits);
        byte[] response = (pki.Response(Now) with { ResponderName = null, ResponderKeyHash = keyHash }).Build();
        int[] position = [0, 0, 0];

        AssertStatus(OcspStapleStatus.Good, pki, ChangeBasic(response, basic => SignIfSent(pki, Change(basic, position, WithLongLength), forSchannel)), forSchannel);
        AssertStatus(OcspStapleStatus.Malformed, pki, ChangeBasic(response, basic => SignIfSent(pki, Change(basic, position, InParts), forSchannel)), forSchannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AChangedResponseInBerIsStillRefused(bool forSchannel)
    {
        using OcspTestPki pki = new();
        byte[] forged = (pki.Response(Now) with { CorruptSignature = true }).Build();

        AssertStatus(OcspStapleStatus.SignatureInvalid, pki, ChangeBasic(forged, WithLongLength), forSchannel);
        AssertStatus(OcspStapleStatus.SignatureInvalid, pki, ChangeBasic(forged, WithIndefiniteLength), forSchannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AResponseInBerCutShortIsMalformed(bool forSchannel)
    {
        using OcspTestPki pki = new();
        byte[] response = WithIndefiniteLength(ChangeBasic(pki.Response(Now).Build(), WithIndefiniteLength));

        for (int length = 1; length < response.Length; length++)
        {
            OcspStapleStatus status = StatusOf(pki, response[..length], forSchannel);
            Assert.AreEqual(OcspStapleStatus.Malformed, status, $"{length} of {response.Length} bytes");
        }
    }

    private void AssertBoth(bool forSchannel, OcspStapleStatus goodBecomes, Func<byte[], byte[]> change) =>
        AssertStatus(goodBecomes, OcspStapleStatus.Revoked, change, forSchannel);

    private void AssertStatus(OcspStapleStatus goodBecomes, OcspStapleStatus revokedBecomes, Func<byte[], byte[]> change, bool forSchannel)
    {
        using OcspTestPki pki = new();
        AssertStatus(goodBecomes, pki, change(pki.Response(Now).Build()), forSchannel);
        AssertStatus(revokedBecomes, pki, change(Revoked(pki).Build()), forSchannel);
    }

    private void AssertStatusSignedAsSent(OcspStapleStatus goodBecomes, int[] position, Func<byte[], byte[]> change, bool forSchannel)
    {
        using OcspTestPki pki = new();
        byte[] Rewrite(byte[] response) => ChangeBasic(response, basic => Sign(pki, Change(basic, position, change)));

        AssertStatus(goodBecomes, pki, Rewrite(pki.Response(Now).Build()), forSchannel);
        AssertStatus(goodBecomes == OcspStapleStatus.Good ? OcspStapleStatus.Revoked : goodBecomes, pki, Rewrite(Revoked(pki).Build()), forSchannel);
    }

    private void AssertStatus(OcspStapleStatus expected, OcspTestPki pki, byte[] response, bool forSchannel)
    {
        Diagnostics.Bytes("response", response);
        OcspStapleStatus status = StatusOf(pki, response, forSchannel);
        Diagnostics.Assert("status", expected, status);
        Assert.AreEqual(expected, status);
    }

    private static OcspStapleStatus StatusOf(OcspTestPki pki, byte[] response, bool forSchannel) => forSchannel
        ? OcspStapleVerifier.VerifyForSchannelRevocationCheck(response, pki.Chain, Now).Status
        : OcspStapleVerifier.Verify(response, pki.Chain, Now).Status;

    private static OcspResponseBuilder Revoked(OcspTestPki pki) =>
        pki.Response(Now) with { CertStatus = OcspStapleStatus.Revoked, RevocationReason = 1 };

    // Signs the response data of a BasicOCSPResponse again, as it stands.
    private static byte[] Sign(OcspTestPki pki, byte[] basic)
    {
        List<byte[]> fields = ValuesIn(ContentsOf(basic));
        byte[] signature = pki.CaKey.SignData(fields[0], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return Encode(SequenceTag, [.. fields[0], .. fields[1], .. Encode(BitStringTag, [0, .. signature])]);
    }

    private static byte[] SignIfSent(OcspTestPki pki, byte[] basic, bool forSchannel) => forSchannel ? Sign(pki, basic) : basic;

    private static byte[] ChangeBasic(byte[] response, Func<byte[], byte[]> change) =>
        Change(response, Octets, octets => Encode(OctetStringTag, change(ContentsOf(octets))));

    // Changes the value at a position, writing what holds it with DER lengths again.
    private static byte[] Change(byte[] value, ReadOnlySpan<int> position, Func<byte[], byte[]> change)
    {
        if (position.IsEmpty)
        {
            return change(value);
        }

        List<byte[]> values = ValuesIn(ContentsOf(value));
        values[position[0]] = Change(values[position[0]], position[1..], change);
        return Encode(value[0], [.. values.SelectMany(part => part)]);
    }

    private static List<byte[]> ValuesIn(byte[] contents)
    {
        List<byte[]> values = [];
        AsnReader reader = new(contents, AsnEncodingRules.BER);
        while (reader.HasData)
        {
            values.Add(reader.ReadEncodedValue().ToArray());
        }

        return values;
    }

    private static byte[] ContentsOf(byte[] value) => new AsnReader(value, AsnEncodingRules.BER).PeekContentBytes().ToArray();

    private static byte[] WithLongLength(byte[] value)
    {
        byte[] contents = ContentsOf(value);
        return [value[0], 0x84, 0, 0, (byte)(contents.Length >> 8), (byte)contents.Length, .. contents];
    }

    private static byte[] WithIndefiniteLength(byte[] value) => [value[0], 0x80, .. ContentsOf(value), 0, 0];

    private static byte[] InParts(byte[] octetString)
    {
        byte[] contents = ContentsOf(octetString);
        int half = contents.Length / 2;
        return Encode(OctetStringTag | Constructed, [.. Encode(OctetStringTag, contents[..half]), .. Encode(OctetStringTag, contents[half..])]);
    }

    private static byte[] SignatureInParts(byte[] bitString)
    {
        byte[] contents = ContentsOf(bitString);
        int half = contents.Length / 2;
        return Encode(BitStringTag | Constructed, [.. Encode(BitStringTag, contents[..half]), .. Encode(BitStringTag, [0, .. contents[half..]])]);
    }

    private static byte[] Encode(byte tag, byte[] contents) => contents.Length switch
    {
        < 0x80 => [tag, (byte)contents.Length, .. contents],
        < 0x100 => [tag, 0x81, (byte)contents.Length, .. contents],
        _ => [tag, 0x82, (byte)(contents.Length >> 8), (byte)contents.Length, .. contents],
    };
}
