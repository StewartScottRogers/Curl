using System.Formats.Asn1;
using System.Numerics;

namespace Curl.Tls;

/// <summary>
/// A <c>BasicOCSPResponse</c> (RFC 6960 section 4.2.1), read out of the
/// <c>OCSPResponse</c> a server staples: the signed <c>tbsResponseData</c>, its signature,
/// the responder's ID (by name or by key hash), the single responses, and the
/// certificates that came with it. It may be BER that is not DER, within the limits of <see cref="Read" /> (ADR-1913).
/// </summary>
/// <param name="ResponseData">The <c>tbsResponseData</c> the signature is checked over: with DER lengths for <c>--cert-status</c>, as sent for the Schannel build.</param>
/// <param name="SignatureAlgorithm">The <c>AlgorithmIdentifier</c> of the responder's signature, with DER lengths.</param>
/// <param name="Signature">The contents of the <c>signature</c> bit string, empty when it was sent in parts.</param>
/// <param name="ResponderName">The <c>Name</c> of a <c>byName</c> responder ID as sent, otherwise <see langword="null" />.</param>
/// <param name="ResponderKeyHash">The SHA-1 key hash of a <c>byKey</c> responder ID, otherwise <see langword="null" />.</param>
/// <param name="Responses">The single responses, in order.</param>
/// <param name="Certificates">The DER certificates in <c>certs</c>, which may hold a delegated responder's.</param>
internal sealed record OcspBasicResponse(
    byte[] ResponseData,
    byte[] SignatureAlgorithm,
    byte[] Signature,
    byte[]? ResponderName,
    byte[]? ResponderKeyHash,
    IReadOnlyList<OcspSingleResponse> Responses,
    IReadOnlyList<byte[]> Certificates)
{
    /// <summary>The <c>responseStatus</c> of a response that carries <c>responseBytes</c>.</summary>
    public const int Successful = 0;

    // The length octet of a value that ends with two zero octets instead (X.690 section 8.1.3.6).
    private const byte IndefiniteLength = 0x80;

    private const string BasicResponseOid = "1.3.6.1.5.5.7.48.1.1";

    private static readonly Asn1Tag ResponseBytesTag = new(TagClass.ContextSpecific, 0, true);
    private static readonly Asn1Tag VersionTag = new(TagClass.ContextSpecific, 0, true);
    private static readonly Asn1Tag ByNameTag = new(TagClass.ContextSpecific, 1, true);
    private static readonly Asn1Tag ByKeyTag = new(TagClass.ContextSpecific, 2, true);
    private static readonly Asn1Tag ResponseExtensionsTag = new(TagClass.ContextSpecific, 1, true);
    private static readonly Asn1Tag CertificatesTag = new(TagClass.ContextSpecific, 0, true);

    /// <summary>
    /// Reads the <c>OCSPResponse</c> the bytes begin with. What follows it, or follows the <c>BasicOCSPResponse</c> in the octet
    /// string that holds one, is not read, as curl's TLS libraries do not (ADR-1894): only the first response is judged.
    /// Any length may be written as BER allows. A string may be sent in parts only where curl takes one: the <c>response</c>, and not
    /// for the Schannel build, which refuses an indefinite length in the signature's algorithm too (ADR-1913).
    /// </summary>
    /// <param name="ocspResponse">The <c>OCSPResponse</c>, and any bytes after it.</param>
    /// <param name="forSchannel">Whether to read as the Schannel build's revocation check does, rather than as <c>--cert-status</c> does.</param>
    /// <param name="responseStatus">The <c>responseStatus</c>.</param>
    /// <returns>The basic response, or <see langword="null" /> when <paramref name="responseStatus" /> is not <see cref="Successful" />.</returns>
    /// <exception cref="AsnContentException">The bytes do not begin with an <c>OCSPResponse</c> carrying a <c>BasicOCSPResponse</c>.</exception>
    public static OcspBasicResponse? Read(byte[] ocspResponse, bool forSchannel, out int responseStatus)
    {
        AsnReader response = new AsnReader(ocspResponse, AsnEncodingRules.BER).ReadSequence();
        responseStatus = ReadEnumerated(response);
        if (responseStatus != Successful)
        {
            return null;
        }

        AsnReader responseBytes = response.ReadSequence(ResponseBytesTag).ReadSequence();
        response.ThrowIfNotEmpty();
        if (responseBytes.ReadObjectIdentifier() != BasicResponseOid)
        {
            throw new AsnContentException("The OCSP response is not a BasicOCSPResponse.");
        }

        byte[] basic = forSchannel ? ReadUndividedOctetString(responseBytes) : responseBytes.ReadOctetString();
        responseBytes.ThrowIfNotEmpty();
        return ReadBasic(basic, forSchannel);
    }

    /// <summary>
    /// Whether the bytes begin with an <c>OCSPResponse</c>, as OpenSSL's <c>d2i_OCSP_RESPONSE</c> reads one: what follows it and what
    /// its <c>response</c> holds do not matter (measured with curl 8.24.0, ADR-1868).
    /// </summary>
    /// <param name="bytes">The bytes a server stapled.</param>
    /// <returns><see langword="true" /> when they begin with an <c>OCSPResponse</c>.</returns>
    public static bool IsOcspResponse(byte[] bytes)
    {
        try
        {
            AsnReader response = new AsnReader(bytes, AsnEncodingRules.BER).ReadSequence();
            ReadEnumerated(response);
            if (response.HasData)
            {
                AsnReader responseBytes = response.ReadSequence(ResponseBytesTag).ReadSequence();
                responseBytes.ReadObjectIdentifier();
                responseBytes.ReadOctetString();
                responseBytes.ThrowIfNotEmpty();
            }

            response.ThrowIfNotEmpty();
            return true;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    /// <summary>Reads an <c>ENUMERATED</c> value, clamped to <see cref="int" />.</summary>
    /// <param name="reader">The reader positioned at the value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="AsnContentException">The next value is not an <c>ENUMERATED</c>.</exception>
    internal static int ReadEnumerated(AsnReader reader) =>
        (int)BigInteger.Clamp(new BigInteger(reader.ReadEnumeratedBytes().Span, isBigEndian: true), int.MinValue, int.MaxValue);

    // The fields are read from the data with DER lengths, whose values are the ones sent. The responder's name alone is taken as sent:
    // OpenSSL keeps a name's own encoding, and a name that is not the certificate's byte for byte is no match here.
    private static OcspBasicResponse ReadBasic(byte[] basic, bool forSchannel)
    {
        AsnReader sequence = new AsnReader(basic, AsnEncodingRules.BER).ReadSequence();
        ReadOnlyMemory<byte> sentData = sequence.ReadEncodedValue();
        byte[] responseData = BerLengthNormalisation.Normalise(sentData);
        byte[] signatureAlgorithm = ReadSignatureAlgorithm(sequence, forSchannel);
        byte[] signature = ReadSignature(sequence);
        List<byte[]> certificates = ReadCertificates(sequence);
        sequence.ThrowIfNotEmpty();

        (byte[]? name, byte[]? keyHash) = ReadResponderId(ReadAfterVersion(sentData, AsnEncodingRules.BER));
        AsnReader data = ReadAfterVersion(responseData, AsnEncodingRules.DER);
        data.ReadEncodedValue();
        data.ReadGeneralizedTime();
        AsnReader list = data.ReadSequence();
        List<OcspSingleResponse> responses = [];
        while (list.HasData)
        {
            responses.Add(OcspSingleResponse.Read(list));
        }

        if (data.HasData)
        {
            data.ReadSequence(ResponseExtensionsTag);
        }

        data.ThrowIfNotEmpty();
        return new OcspBasicResponse(forSchannel ? sentData.ToArray() : responseData, signatureAlgorithm, signature, name, keyHash, responses, certificates);
    }

    private static AsnReader ReadAfterVersion(ReadOnlyMemory<byte> responseData, AsnEncodingRules rules)
    {
        AsnReader data = new AsnReader(responseData, rules).ReadSequence();
        if (data.PeekTag().HasSameClassAndValue(VersionTag))
        {
            data.ReadEncodedValue();
        }

        return data;
    }

    private static byte[] ReadSignatureAlgorithm(AsnReader sequence, bool forSchannel)
    {
        ReadOnlyMemory<byte> algorithm = sequence.ReadEncodedValue();
        return forSchannel && algorithm.Span[1] == IndefiniteLength
            ? throw new AsnContentException("The signature's algorithm has an indefinite length.")
            : BerLengthNormalisation.Normalise(algorithm);
    }

    // curl takes no signature sent in parts for one that verifies, so it is read as an empty one, which does not either.
    private static byte[] ReadSignature(AsnReader sequence)
    {
        if (sequence.TryReadPrimitiveBitString(out _, out ReadOnlyMemory<byte> signature))
        {
            return signature.ToArray();
        }

        sequence.ReadBitString(out _);
        return [];
    }

    private static byte[] ReadUndividedOctetString(AsnReader reader) => reader.TryReadPrimitiveOctetString(out ReadOnlyMemory<byte> contents)
        ? contents.ToArray()
        : throw new AsnContentException("The octet string is sent in parts.");

    private static (byte[]? Name, byte[]? KeyHash) ReadResponderId(AsnReader data)
    {
        if (data.PeekTag().HasSameClassAndValue(ByNameTag))
        {
            AsnReader byName = data.ReadSequence(ByNameTag);
            byte[] name = byName.ReadEncodedValue().ToArray();
            byName.ThrowIfNotEmpty();
            return (name, null);
        }

        AsnReader byKey = data.ReadSequence(ByKeyTag);
        byte[] keyHash = ReadUndividedOctetString(byKey);
        byKey.ThrowIfNotEmpty();
        return (null, keyHash);
    }

    private static List<byte[]> ReadCertificates(AsnReader sequence)
    {
        List<byte[]> certificates = [];
        if (sequence.HasData)
        {
            AsnReader list = sequence.ReadSequence(CertificatesTag).ReadSequence();
            while (list.HasData)
            {
                certificates.Add(list.ReadEncodedValue().ToArray());
            }
        }

        return certificates;
    }
}
