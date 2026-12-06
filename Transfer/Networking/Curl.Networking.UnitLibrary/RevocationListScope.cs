using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// What a certificate revocation list's extensions say about the certificates it answers for
/// (RFC 5280, 5.2): an unrecognised critical extension, a delta list, an indirect list, a list
/// of some reasons only, and the issuing distribution point's name and CA / user scope. A list
/// outside its scope cannot say a certificate is not revoked (STD-113).
/// </summary>
internal sealed class RevocationListScope
{
    private const string AuthorityKeyIdentifier = "2.5.29.35";
    private const string CrlNumber = "2.5.29.20";
    private const string IssuerAlternativeName = "2.5.29.18";
    private const string FreshestCrl = "2.5.29.46";
    private const string AuthorityInformationAccess = "1.3.6.1.5.5.7.1.1";
    private const string IssuingDistributionPoint = "2.5.29.28";
    private const string DeltaCrlIndicator = "2.5.29.27";

    private static readonly Asn1Tag ContextTag0 = new(TagClass.ContextSpecific, 0);
    private static readonly Asn1Tag ContextTag1 = new(TagClass.ContextSpecific, 1);
    private static readonly Asn1Tag ContextTag2 = new(TagClass.ContextSpecific, 2);
    private static readonly Asn1Tag ContextTag4 = new(TagClass.ContextSpecific, 4);
    private static readonly Asn1Tag ContextTag5 = new(TagClass.ContextSpecific, 5);
    private static readonly Asn1Tag ContextTag6 = new(TagClass.ContextSpecific, 6);

    private byte[]? _authorityKeyIdentifier;
    private BigInteger? _authorityCertificateSerial;
    private List<string>? _distributionPointAddresses;
    private bool _onlyContainsUserCerts;
    private bool _onlyContainsCaCerts;

    /// <summary>Gets whether the list is a delta list (RFC 5280, 5.2.4): never the whole answer on its own.</summary>
    public bool IsDelta { get; private set; }

    /// <summary>Gets the list's <c>cRLNumber</c>, or <see langword="null" /> when it has none.</summary>
    public BigInteger? Number { get; private set; }

    /// <summary>Gets the <c>BaseCRLNumber</c> of a delta list, or <see langword="null" /> for a list that is not one.</summary>
    public BigInteger? BaseNumber { get; private set; }

    /// <summary>Gets the value of the list's <c>freshestCRL</c> extension, or <see langword="null" /> when it has none.</summary>
    public byte[]? FreshestCrlValue { get; private set; }

    /// <summary>Gets or sets whether the list can answer for no certificate at all.</summary>
    public bool Unusable { get; set; }

    /// <summary>Gets whether the list carries a critical extension this reader does not recognise.</summary>
    public bool HasUnhandledCriticalExtension { get; private set; }

    /// <summary>Gets whether the list's issuing distribution point says it is an indirect list.</summary>
    public bool IsIndirect { get; private set; }

    /// <summary>
    /// Returns whether the list answers for <paramref name="certificate" /> as OpenSSL's scope check does:
    /// its issuing distribution point, when it names addresses, names one of the certificate's own
    /// CRL distribution points.
    /// </summary>
    /// <param name="certificate">The certificate checked.</param>
    /// <param name="certificateDistributionPoints">The certificate's own CRL distribution point addresses.</param>
    /// <returns><see langword="true" /> when the scope covers it.</returns>
    public bool CoversAnyOf(X509Certificate2 certificate, IReadOnlyList<Uri> certificateDistributionPoints) =>
        !Unusable && !IsDelta && AdmitsKindOf(certificate)
        && (_distributionPointAddresses is null || certificateDistributionPoints.Any(NamesAddress));

    /// <summary>Reads the list's <c>[0] EXPLICIT Extensions</c>, when the list has them.</summary>
    /// <param name="signed">The reader positioned after the revoked certificates.</param>
    /// <returns>The scope the extensions give.</returns>
    public static RevocationListScope Read(AsnReader signed)
    {
        var scope = new RevocationListScope();
        if (!signed.HasData)
        {
            return scope;
        }

        try
        {
            var extensions = signed.ReadSequence(ContextTag0).ReadSequence();
            while (extensions.HasData)
            {
                scope.ReadListExtension(extensions.ReadSequence());
            }
        }
        catch (AsnContentException)
        {
            scope.Unusable = true;
        }

        return scope;
    }

    /// <summary>
    /// Returns whether an entry's extensions are malformed. Only malformed ones make the list
    /// unusable: the Schannel build ignores an entry's unrecognised critical extension and its
    /// certificate issuer one (STD-162), so they never leave a list "unknown".
    /// </summary>
    /// <param name="entry">The entry's reader, positioned at its <c>crlEntryExtensions</c>.</param>
    /// <returns><see langword="true" /> when the extensions do not parse.</returns>
    public static bool EntryExtensionsAreUnusable(AsnReader entry)
    {
        try
        {
            var extensions = entry.ReadSequence();
            while (extensions.HasData)
            {
                var extension = extensions.ReadSequence();
                extension.ReadObjectIdentifier();
                if (extension.PeekTag().HasSameClassAndValue(Asn1Tag.Boolean))
                {
                    extension.ReadBoolean();
                }
            }

            return false;
        }
        catch (AsnContentException)
        {
            return true;
        }
    }

    /// <summary>Returns whether an entry's <c>crlEntryExtensions</c> carry the reason code removeFromCRL (8).</summary>
    /// <param name="extensions">The entry's encoded extensions, empty when it has none.</param>
    /// <returns><see langword="true" /> when the reasonCode extension is removeFromCRL.</returns>
    public static bool EntryReasonIsRemoveFromCrl(ReadOnlyMemory<byte> extensions)
    {
        if (extensions.IsEmpty)
        {
            return false;
        }

        var list = new AsnReader(extensions, AsnEncodingRules.DER).ReadSequence();
        while (list.HasData)
        {
            var extension = list.ReadSequence();
            var isReasonCode = extension.ReadObjectIdentifier() == "2.5.29.21";
            if (extension.PeekTag().HasSameClassAndValue(Asn1Tag.Boolean))
            {
                extension.ReadBoolean();
            }

            if (isReasonCode)
            {
                return new AsnReader(extension.ReadOctetString(), AsnEncodingRules.DER).ReadEnumeratedValue<CrlReason>() == CrlReason.RemoveFromCrl;
            }
        }

        return false;
    }

    private enum CrlReason
    {
        RemoveFromCrl = 8,
    }

    /// <summary>Returns whether the list answers for <paramref name="certificate" /> fetched from <paramref name="distributionPoint" />.</summary>
    /// <param name="certificate">The certificate checked.</param>
    /// <param name="distributionPoint">The address the list came from.</param>
    /// <returns><see langword="true" /> when the scope covers it.</returns>
    public bool Covers(X509Certificate2 certificate, Uri distributionPoint)
    {
        return !Unusable && !IsDelta && AdmitsKindOf(certificate) && NamesAddress(distributionPoint);
    }

    /// <summary>
    /// Returns whether the list is a delta list that updates a base list numbered
    /// <paramref name="baseListNumber" /> and answers for <paramref name="certificate" />'s kind (RFC 5280, 5.2.4).
    /// </summary>
    /// <param name="certificate">The certificate checked.</param>
    /// <param name="baseListNumber">The <c>cRLNumber</c> of the base list, or <see langword="null" /> when it has none.</param>
    /// <returns><see langword="true" /> when the delta list is usable with that base list.</returns>
    public bool CoversAsDelta(X509Certificate2 certificate, BigInteger? baseListNumber) =>
        !Unusable && IsDelta && baseListNumber >= BaseNumber && AdmitsKindOf(certificate);

    /// <summary>
    /// Returns whether the lists authority key identifier fits <paramref name="issuer" /> as OpenSSLs <c>x509_check_akid</c> does: a key identifier is compared only when the issuer has a subject key identifier, and a serial number only when the list names one. A list with no identifier fits any issuer.
    /// </summary>
    /// <param name="issuer">The certificate the list is checked against.</param>
    /// <returns><see langword="false" /> when the list names another key or certificate.</returns>
    public bool AuthorityKeyFits(X509Certificate2 issuer)
    {
        var subjectKey = issuer.Extensions.OfType<X509SubjectKeyIdentifierExtension>().FirstOrDefault();
        if (_authorityKeyIdentifier is not null && subjectKey is not null && !subjectKey.SubjectKeyIdentifierBytes.Span.SequenceEqual(_authorityKeyIdentifier))
        {
            return false;
        }

        return _authorityCertificateSerial is not { } serial || serial == new BigInteger(issuer.SerialNumberBytes.Span, isUnsigned: false, isBigEndian: true);
    }

    private bool AdmitsKindOf(X509Certificate2 certificate)
    {
        var isCa = certificate.Extensions.OfType<X509BasicConstraintsExtension>().Any(constraints => constraints.CertificateAuthority);
        return (!_onlyContainsUserCerts || !isCa) && (!_onlyContainsCaCerts || isCa);
    }

    private bool NamesAddress(Uri distributionPoint) =>
        _distributionPointAddresses is null
        || _distributionPointAddresses.Any(address => Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri == distributionPoint);

    private void ReadListExtension(AsnReader extension)
    {
        var oid = extension.ReadObjectIdentifier();
        var critical = extension.PeekTag().HasSameClassAndValue(Asn1Tag.Boolean) && extension.ReadBoolean();
        var value = extension.ReadOctetString();
        switch (oid)
        {
            case IssuingDistributionPoint:
                ReadIssuingDistributionPoint(value);
                break;
            case CrlNumber:
                Number = new AsnReader(value, AsnEncodingRules.DER).ReadInteger();
                break;
            case DeltaCrlIndicator:
                IsDelta = true;
                BaseNumber = new AsnReader(value, AsnEncodingRules.DER).ReadInteger();
                break;
            case FreshestCrl:
                FreshestCrlValue = value;
                break;
            case AuthorityKeyIdentifier:
                ReadAuthorityKeyIdentifier(value);
                break;
            case IssuerAlternativeName or AuthorityInformationAccess:
                break;
            default:
                HasUnhandledCriticalExtension |= critical;
                Unusable |= critical;
                break;
        }
    }

    // AuthorityKeyIdentifier: keyIdentifier [0], authorityCertIssuer [1] (not compared) and authorityCertSerialNumber [2].
    private void ReadAuthorityKeyIdentifier(byte[] value)
    {
        var reader = new AsnReader(value, AsnEncodingRules.DER).ReadSequence();
        while (reader.HasData)
        {
            var tag = reader.PeekTag();
            if (tag.HasSameClassAndValue(ContextTag0))
            {
                _authorityKeyIdentifier = reader.ReadOctetString(ContextTag0);
            }
            else if (tag.HasSameClassAndValue(ContextTag2))
            {
                _authorityCertificateSerial = reader.ReadInteger(ContextTag2);
            }
            else
            {
                reader.ReadEncodedValue();
            }
        }
    }

    private void ReadIssuingDistributionPoint(byte[] value)
    {
        var reader = new AsnReader(value, AsnEncodingRules.DER).ReadSequence();
        while (reader.HasData)
        {
            ReadIssuingDistributionPointField(reader);
        }
    }

    private void ReadIssuingDistributionPointField(AsnReader reader)
    {
        var tag = reader.PeekTag();
        if (tag.HasSameClassAndValue(ContextTag0))
        {
            ReadDistributionPointName(reader.ReadSequence(ContextTag0));
        }
        else if (tag.HasSameClassAndValue(ContextTag1))
        {
            _onlyContainsUserCerts = reader.ReadBoolean(ContextTag1);
        }
        else if (tag.HasSameClassAndValue(ContextTag2))
        {
            _onlyContainsCaCerts = reader.ReadBoolean(ContextTag2);
        }
        else if (tag.HasSameClassAndValue(ContextTag4))
        {
            IsIndirect = reader.ReadBoolean(ContextTag4);
            Unusable |= IsIndirect;
        }
        else if (tag.HasSameClassAndValue(ContextTag5))
        {
            Unusable |= reader.ReadBoolean(ContextTag5);
        }
        else
        {
            // onlySomeReasons [3], or a field this reader does not know: the list's scope is not known.
            reader.ReadEncodedValue();
            Unusable = true;
        }
    }

    // DistributionPointName: fullName [0] GeneralNames; a nameRelativeToCRLIssuer [1] is not matched.
    private void ReadDistributionPointName(AsnReader name)
    {
        if (!name.PeekTag().HasSameClassAndValue(ContextTag0))
        {
            Unusable = true;
            return;
        }

        var generalNames = name.ReadSequence(ContextTag0);
        _distributionPointAddresses ??= [];
        while (generalNames.HasData)
        {
            if (generalNames.PeekTag().HasSameClassAndValue(ContextTag6))
            {
                _distributionPointAddresses.Add(generalNames.ReadCharacterString(UniversalTagNumber.IA5String, ContextTag6));
            }
            else
            {
                generalNames.ReadEncodedValue();
            }
        }
    }
}
