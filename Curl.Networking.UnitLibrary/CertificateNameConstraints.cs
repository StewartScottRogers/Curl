using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Evaluates the name constraints of the CA certificates in a chain against the names of the server
/// certificate and of the intermediates below them. Windows' chain engine never
/// evaluates the constraints of a non-self-signed <c>--cacert</c> anchor (it reports only a partial chain),
/// yet curl's Schannel build refuses the chain with <c>CERT_TRUST_HAS_NOT_PERMITTED_NAME_CONSTRAINT</c>
/// or <c>CERT_TRUST_HAS_EXCLUDED_NAME_CONSTRAINT</c> (BL-5375).
/// </summary>
internal static class CertificateNameConstraints
{
    /// <summary>
    /// Schannel's <c>CERT_TRUST_HAS_NOT_SUPPORTED_NAME_CONSTRAINT</c>: the Schannel build's refusal of an
    /// otherName under a permitted subtree whose value is not a character string (BL-6011), and the OpenSSL
    /// build's refusal of a subject CN holding a NUL, or of a subject emailAddress that is not an IA5String
    /// (<c>X509_V_ERR_UNSUPPORTED_NAME_SYNTAX</c>), of a SmtpUTF8Mailbox it cannot compare (BL-6047), and of an
    /// rfc822Name with no <c>@</c> under an rfc822Name constraint (BL-6054). The Schannel build also refuses
    /// with it a server certificate's registeredID name under any name constraints (BL-6107), and its
    /// x400Address and ediPartyName names likewise (BL-6128).
    /// </summary>
    internal const int UnsupportedNameSyntax = 0x1000;

    /// <summary>
    /// The OpenSSL build's refusal of an otherName under a constraint of its type-id (BL-6047), or of a
    /// registeredID, x400Address or ediPartyName under a constraint of its kind (BL-6107, BL-6128)
    /// (<c>X509_V_ERR_UNSUPPORTED_CONSTRAINT_TYPE</c>); a bit no <see cref="X509ChainStatusFlags" /> value uses.
    /// </summary>
    internal const int UnsupportedConstraintType = 0x2000_0000;

    /// <summary>
    /// The OpenSSL build's refusal of a SmtpUTF8Mailbox under an rfc822Name constraint it cannot decode
    /// (<c>X509_V_ERR_UNSPECIFIED</c>, BL-6047); a bit no <see cref="X509ChainStatusFlags" /> value uses.
    /// </summary>
    internal const int UnspecifiedError = 0x4000_0000;

    /// <summary>Schannel's <c>CERT_TRUST_HAS_NOT_PERMITTED_NAME_CONSTRAINT</c>.</summary>
    internal const int NotPermitted = 0x4000;

    /// <summary>Schannel's <c>CERT_TRUST_HAS_EXCLUDED_NAME_CONSTRAINT</c>.</summary>
    internal const int Excluded = 0x8000;

    private const string NameConstraintsOid = "2.5.29.30";

    private const string CommonNameOid = "2.5.4.3";

    private const string EmailAddressOid = "1.2.840.113549.1.9.1";

    private const string AlternativeNameOid = "2.5.29.17";

    private const string UserPrincipalNameOid = "1.3.6.1.4.1.311.20.2.3";

    // An empty directory name is the two bytes of an empty SEQUENCE.
    private const int EmptyNameLength = 2;

    // An otherName: its type-id, then its value inside a second tag like this one.
    private static readonly Asn1Tag OtherNameTag = new(TagClass.ContextSpecific, 0, true);

    private static readonly Asn1Tag DnsNameTag = new(TagClass.ContextSpecific, 2);

    private static readonly Asn1Tag IpAddressTag = new(TagClass.ContextSpecific, 7);

    private static readonly Asn1Tag EmailTag = new(TagClass.ContextSpecific, 1);

    private static readonly Asn1Tag UriTag = new(TagClass.ContextSpecific, 6);

    private static readonly Asn1Tag DirectoryNameTag = new(TagClass.ContextSpecific, 4, true);

    // The name kinds neither build compares with a subtree (BL-6107, BL-6128): x400Address, ediPartyName and
    // registeredID.
    private static readonly Asn1Tag[] UncomparableNameTags =
        [new(TagClass.ContextSpecific, 3, true), new(TagClass.ContextSpecific, 5, true), new(TagClass.ContextSpecific, 8)];

    // The name kinds whose constraint is a primitive string or octet string.
    private static readonly Asn1Tag[] OctetNameTags = [DnsNameTag, IpAddressTag, EmailTag, UriTag];

    // Every kind of subtree read, and of alternative name the OpenSSL build checks constraints for.
    private static readonly Asn1Tag[] ConstrainedNameTags = [OtherNameTag, DirectoryNameTag, .. UncomparableNameTags, .. OctetNameTags];

    // The alternative names the Schannel build takes in extension order: its DNS names and addresses are listed apart.
    private static readonly Asn1Tag[] SchannelAlternativeNameTags = [OtherNameTag, DirectoryNameTag, EmailTag, UriTag, .. UncomparableNameTags];

    /// <summary>
    /// Finds the first name constraint a certificate's names break. The Schannel build reads the CAs from the
    /// leaf upwards and, for each, checks the server certificate's names and then each intermediate's below
    /// it, every name against the permitted subtrees before any against the excluded ones. Of the server
    /// certificate's subject emailAddresses it checks only the first, and none when an alternative name is
    /// an rfc822Name; of an intermediate's, none, nor its subject CN as a DNS name. The OpenSSL build
    /// checks the certificates from the top of the chain down, a self-issued one only when it is the
    /// server's own, each against the CAs above it from the top down, and takes the names one at a time,
    /// each against the permitted then the excluded subtrees: the subject, every emailAddress of it, then
    /// the alternative names in the order the certificate holds them, and last, for the server certificate,
    /// its subject CNs. The OpenSSL build checks a SmtpUTF8Mailbox otherName against the rfc822Name
    /// subtrees, and refuses any other otherName that a subtree of its type-id applies to, and a
    /// registeredID, x400Address or ediPartyName that a subtree of its kind applies to. The Schannel build
    /// refuses those three kinds under any authority's constraints, whatever kinds they name.
    /// </summary>
    /// <param name="chain">The chain built for the server certificate, leaf first.</param>
    /// <param name="matchesSchannelBuild">
    /// Whether every subject CN of a leaf with no dNSName is checked as a DNS name, as curl's Schannel
    /// build (CryptoAPI) does; otherwise only a CN that looks like a host name is, as in the OpenSSL build.
    /// Both builds read the subject CNs and emailAddresses of multi-valued relative names too.
    /// </param>
    /// <returns>
    /// <see cref="NotPermitted" />, <see cref="Excluded" />, <see cref="UnsupportedNameSyntax" />,
    /// <see cref="UnsupportedConstraintType" />, <see cref="UnspecifiedError" />, or 0 when no constraint is broken.
    /// For a registeredID, x400Address or ediPartyName the Schannel build sets
    /// <see cref="UnsupportedNameSyntax" /> beside any <see cref="NotPermitted" /> or <see cref="Excluded" />
    /// the other names earn.
    /// </returns>
    internal static int FindViolation(X509Chain chain, bool matchesSchannelBuild = false) =>
        chain.ChainElements.Count < 2
            ? 0
            : FindViolationAmong(OpenSslVerifyResult.CertificatesOf(chain)[..CountThroughAnchor(chain)], matchesSchannelBuild);

    /// <summary>
    /// Finds the first name constraint broken among certificates already in chain order, as
    /// <see cref="FindViolation(X509Chain, bool)" /> does for the chain's certificates through the anchor.
    /// </summary>
    /// <param name="certificates">The server certificate first, then each issuer up to the anchor.</param>
    /// <param name="matchesSchannelBuild">Whether to check as curl's Schannel build does, else as its OpenSSL build.</param>
    /// <returns>What <see cref="FindViolation(X509Chain, bool)" /> returns.</returns>
    internal static int FindViolationAmong(X509Certificate2[] certificates, bool matchesSchannelBuild)
    {
        try
        {
            return matchesSchannelBuild
                ? FindSchannelViolationAmong(certificates)
                : FindOpenSslViolation(certificates);
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            // A server-controlled name or constraint that does not decode is a refused chain (BL-5415).
            return NotPermitted;
        }
    }

    // The Schannel build checks each CA's constraints against the server certificate's names and against the
    // names of every intermediate CA below that CA, as the CAs are read from the leaf upwards (BL-6209). The
    // names are read only once some CA carries constraints, and each certificate's only once (BL-5424).
    private static int FindSchannelViolationAmong(X509Certificate2[] certificates)
    {
        var names = certificates
            .Select((certificate, index) => new Lazy<CheckedNames>(() => ReadSchannelNames(certificate, isIntermediate: index > 0)))
            .ToArray();
        return Enumerable.Range(1, certificates.Length - 1)
            .Select(authority => (Authority: authority, Constraints: certificates[authority].Extensions[NameConstraintsOid]))
            .Where(found => found.Constraints is not null)
            .SelectMany(found => names.Take(found.Authority).Select(subject => FindViolation(found.Constraints!, subject.Value)))
            .FirstOrDefault(violation => violation != 0);
    }

    // OpenSSL's check_name_constraints takes the certificates from the top of the chain (or the listed anchor)
    // down, a self-issued one only when it is the server's own, and checks each against the CAs above it, the
    // highest first; the first refusal is its answer (BL-5950, BL-5953).
    private static int FindOpenSslViolation(X509Certificate2[] certificates) =>
        Enumerable.Range(0, certificates.Length)
            .Reverse()
            .Where(index => index == 0 || !OpenSslVerifyResult.IsSelfIssued(certificates[index]))
            .Select(index => FindViolationAgainst(
                certificates.Skip(index + 1).Reverse(), () => ReadOpenSslNames(certificates[index], isServerCertificate: index == 0)))
            .FirstOrDefault(violation => violation != 0);

    // The first violation of the authorities' constraints, taken in the order given. The names are read only
    // once some authority carries constraints (BL-5424).
    private static int FindViolationAgainst(IEnumerable<X509Certificate2> authorities, Func<CheckedNames> readNames)
    {
        var constraints = authorities.Select(authority => authority.Extensions[NameConstraintsOid]).OfType<X509Extension>().ToList();
        if (constraints.Count == 0)
        {
            return 0;
        }

        var names = readNames();
        return constraints.Select(extension => FindViolation(extension, names)).FirstOrDefault(violation => violation != 0);
    }

    // A certificate the custom trust store lists is the anchor: those above it, sent by the server, do not apply (BL-5444).
    private static int CountThroughAnchor(X509Chain chain)
    {
        var elements = chain.ChainElements;
        var anchor = Enumerable.Range(1, elements.Count - 1)
            .Where(index => chain.ChainPolicy.CustomTrustStore.Any(listed => listed.RawDataMemory.Span.SequenceEqual(elements[index].Certificate.RawDataMemory.Span)))
            .Select(index => index + 1)
            .FirstOrDefault();
        return anchor == 0 ? elements.Count : anchor;
    }

    // How a build checks a group of names against one authority's subtrees.
    private delegate int NamesCheck(
        List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> excluded, List<(Asn1Tag Tag, byte[] Value)> names);

    private static readonly NamesCheck SchannelNamesCheck = FindSchannelViolation;

    private static readonly NamesCheck OpenSslNamesCheck = FindOpenSslViolationOfNames;

    // A certificate's names in the groups checked one after another (all of them at once in the Schannel build,
    // one name each in the OpenSSL build), the build's check of a group, the subject CNs the OpenSSL build
    // checks after the names, one by one, and whether the names stop short at a subject emailAddress the OpenSSL
    // build refuses to check.
    private sealed record CheckedNames(
        List<List<(Asn1Tag Tag, byte[] Value)>> CheckedTogether,
        NamesCheck Check,
        List<string> OpenSslCommonNames,
        bool StopsAtUnsupportedEmailAddress = false);

    // Both builds check the subject CN as a DNS name when the leaf has no dNSName SAN (BL-5432, BL-5829); the
    // Schannel build never checks an intermediate CA's CN that way (BL-6209).
    private static CheckedNames ReadSchannelNames(X509Certificate2 certificate, bool isIntermediate)
    {
        var dnsNames = ListDnsNames(certificate);
        var checkedDnsNames = dnsNames.Count > 0 || isIntermediate ? dnsNames : ListEveryCommonName(certificate);
        return new CheckedNames([ListSchannelNames(certificate, checkedDnsNames, isIntermediate)], SchannelNamesCheck, []);
    }

    private static List<string> ListDnsNames(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .SelectMany(extension => extension.EnumerateDnsNames())
            .ToList();

    // OpenSSL's NAME_CONSTRAINTS_check takes the subject's directoryName, then each subject emailAddress, and
    // stops at one that is not an IA5String, before any alternative name or CN (BL-5942). It takes the
    // alternative names in the extension's order and answers for the first name it refuses (BL-5950). Only the
    // server certificate's CNs are checked, and only when it has no dNSName (BL-5953).
    private static CheckedNames ReadOpenSslNames(X509Certificate2 certificate, bool isServerCertificate)
    {
        var checksCommonNames = isServerCertificate && ListDnsNames(certificate).Count == 0;
        var encodedEmailAddresses = ListEveryEncodedAttribute(certificate, EmailAddressOid);
        var emailAddresses = encodedEmailAddresses.TakeWhile(IsIa5String).SelectMany(value => DecodeCharacterString(value)).ToList();
        var subjectNames = ListSubjectNames(certificate, emailAddresses);
        return emailAddresses.Count < encodedEmailAddresses.Count
            ? new CheckedNames(CheckOneByOne(subjectNames), OpenSslNamesCheck, [], StopsAtUnsupportedEmailAddress: true)
            : new CheckedNames(
                CheckOneByOne(subjectNames.Concat(ListAlternativeNames(certificate, ConstrainedNameTags))),
                OpenSslNamesCheck,
                checksCommonNames ? ListEveryCommonName(certificate) : []);
    }

    private static List<List<(Asn1Tag Tag, byte[] Value)>> CheckOneByOne(IEnumerable<(Asn1Tag Tag, byte[] Value)> names) =>
        names.Select(name => new List<(Asn1Tag Tag, byte[] Value)> { name }).ToList();

    private static bool IsIa5String(byte[] encoded) =>
        Asn1Tag.Decode(encoded, out _).HasSameClassAndValue(new Asn1Tag(UniversalTagNumber.IA5String));

    private static List<(Asn1Tag Tag, byte[] Value)> ListSchannelNames(X509Certificate2 certificate, List<string> dnsNames, bool isIntermediate)
    {
        var names = dnsNames.Select(DnsName).ToList();
        names.AddRange(certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .SelectMany(extension => extension.EnumerateIPAddresses())
            .Select(address => (IpAddressTag, address.GetAddressBytes())));

        // otherName, directoryName, rfc822Name and URI names are constrained too; the subject counts as a directoryName (BL-5436)
        // and its first emailAddress attribute as an rfc822Name when no alternative name is one
        // (RFC 5280 Â§4.2.1.10, BL-5804); CryptoAPI reads no later emailAddress (BL-6026), and none of an intermediate CA (BL-6209).
        var alternativeNames = ListAlternativeNames(certificate, SchannelAlternativeNameTags);
        var emailAddressCount = isIntermediate || alternativeNames.Exists(name => name.Tag == EmailTag) ? 0 : 1;
        names.AddRange(ListSubjectNames(certificate, ListEveryAttribute(certificate, EmailAddressOid).Take(emailAddressCount).ToList()));
        names.AddRange(alternativeNames);
        return names;
    }

    private static (Asn1Tag Tag, byte[] Value) DnsName(string name) => (DnsNameTag, System.Text.Encoding.ASCII.GetBytes(name));

    private static List<(Asn1Tag Tag, byte[] Value)> ListSubjectNames(X509Certificate2 leaf, List<string> emailAddresses)
    {
        var names = new List<(Asn1Tag, byte[])>();
        if (leaf.SubjectName.RawData.Length > EmptyNameLength)
        {
            names.Add((DirectoryNameTag, leaf.SubjectName.RawData));
        }

        names.AddRange(emailAddresses.Select(address => (EmailTag, System.Text.Encoding.ASCII.GetBytes(address))));
        return names;
    }

    // The alternative names of the kinds asked for, in the order the extension holds them.
    private static List<(Asn1Tag Tag, byte[] Value)> ListAlternativeNames(X509Certificate2 leaf, Asn1Tag[] kinds)
    {
        var names = new List<(Asn1Tag, byte[])>();
        var extension = leaf.Extensions[AlternativeNameOid];
        if (extension is null)
        {
            return names;
        }

        var reader = new AsnReader(extension.RawData, AsnEncodingRules.DER).ReadSequence();
        while (reader.HasData)
        {
            var tag = reader.PeekTag();
            if (kinds.Contains(tag))
            {
                names.Add((tag, ReadNameValue(reader, tag)));
            }
            else
            {
                reader.ReadEncodedValue();
            }
        }

        return names;
    }

    // A directoryName is an explicitly tagged Name; every other constructed kind (otherName, x400Address,
    // ediPartyName) is kept whole, and every primitive one (a string, octet string or object identifier) as its
    // content bytes.
    private static byte[] ReadNameValue(AsnReader reader, Asn1Tag tag) =>
        tag == DirectoryNameTag ? reader.ReadSequence(tag).ReadEncodedValue().ToArray()
        : tag.IsConstructed ? reader.ReadEncodedValue().ToArray()
        : reader.ReadOctetString(tag);

    // The type-id of an otherName and its value's text, null when the value is not a character string.
    private static (string TypeId, string? Text) ReadOtherName(byte[] encoded)
    {
        var (typeId, value) = ReadEncodedOtherName(encoded);
        return (typeId, DecodeCharacterString(value).SingleOrDefault());
    }

    private static (string TypeId, byte[] Value) ReadEncodedOtherName(byte[] encoded)
    {
        var otherName = new AsnReader(encoded, AsnEncodingRules.DER).ReadSequence(OtherNameTag);
        var typeId = otherName.ReadObjectIdentifier();
        return (typeId, otherName.ReadSequence(OtherNameTag).ReadEncodedValue().ToArray());
    }

    // OpenSSL's NAME_CONSTRAINTS_check_CN takes the CNs in order and stops at the first it refuses. It
    // drops trailing NULs, refuses a NUL inside a CN whatever the constraints' kinds, and checks a CN
    // against DNS constraints only when it looks like a host name (cn2dnsid in crypto/x509/v3_ncons.c).
    private static int FindCommonNameViolation(
        List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> excluded, List<string> commonNames) =>
        commonNames
            .Select(commonName => commonName.TrimEnd('\0'))
            .Select(commonName =>
                commonName.Contains('\0') ? UnsupportedNameSyntax
                : LooksLikeHostName(commonName) ? FindOpenSslNameViolation(permitted, excluded, DnsName(commonName))
                : 0)
            .FirstOrDefault(violation => violation != 0);

    // At least two dot-separated labels of letters, digits, '_' and '-', none empty or edged with '-'.
    private static bool LooksLikeHostName(string commonName)
    {
        var labels = commonName.Split('.');
        return labels.Length > 1 && labels.All(IsHostNameLabel);
    }

    private static bool IsHostNameLabel(string label) =>
        label.Length > 0
        && label[0] != '-'
        && label[^1] != '-'
        && label.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');

    /// <summary>
    /// The subject's CN values in the order they appear, those in a multi-valued relative name included,
    /// as both OpenSSL and CryptoAPI read them. A NUL is kept, a character the string type does not allow
    /// does not throw, and a value that is not a character string is left out.
    /// </summary>
    /// <param name="certificate">The certificate whose subject is read.</param>
    /// <returns>The CN values.</returns>
    internal static List<string> ListEveryCommonName(X509Certificate2 certificate) => ListEveryAttribute(certificate, CommonNameOid);

    private static List<string> ListEveryAttribute(X509Certificate2 certificate, string oid) =>
        ListEveryEncodedAttribute(certificate, oid).SelectMany(value => DecodeCharacterString(value)).ToList();

    // The attributes of a type in encoding order, multi-valued relative names included, as OpenSSL's
    // NAME_CONSTRAINTS_check and its CN check (BL-5940) and CryptoAPI (BL-6007) read them.
    private static List<byte[]> ListEveryEncodedAttribute(X509Certificate2 certificate, string oid)
    {
        var values = new List<byte[]>();
        var relativeNames = new AsnReader(certificate.SubjectName.RawData, AsnEncodingRules.BER).ReadSequence();
        while (relativeNames.HasData)
        {
            var attributes = relativeNames.ReadSetOf();
            while (attributes.HasData)
            {
                var pair = attributes.ReadSequence();
                if (pair.ReadObjectIdentifier() == oid)
                {
                    values.Add(pair.ReadEncodedValue().ToArray());
                }
            }
        }

        return values;
    }

    /// <summary>
    /// Decodes an encoded subject attribute value without validating its characters.
    /// </summary>
    /// <param name="encoded">The value's tag, length and content.</param>
    /// <returns>The decoded string alone, or nothing for a value that is not a character string.</returns>
    internal static string[] DecodeCharacterString(ReadOnlySpan<byte> encoded)
    {
        var tag = AsnDecoder.ReadEncodedValue(encoded, AsnEncodingRules.BER, out var offset, out var length, out _);
        if (tag.TagClass != TagClass.Universal || !CharacterStringTagValues.Contains(tag.TagValue))
        {
            return [];
        }

        System.Text.Encoding encoding = tag.TagValue switch
        {
            UniversalStringTagValue => new System.Text.UTF32Encoding(bigEndian: true, byteOrderMark: false),
            BmpStringTagValue => System.Text.Encoding.BigEndianUnicode,
            _ => System.Text.Encoding.UTF8,
        };
        return [encoding.GetString(encoded.Slice(offset, length))];
    }

    private static int FindViolation(X509Extension extension, CheckedNames names)
    {
        var constraints = new AsnReader(extension.RawData, AsnEncodingRules.DER).ReadSequence();
        var permitted = new List<(Asn1Tag Tag, byte[] Value)>();
        var excluded = new List<(Asn1Tag Tag, byte[] Value)>();
        while (constraints.HasData)
        {
            var tag = constraints.PeekTag();
            var subtrees = constraints.ReadSequence(tag);
            (tag.TagValue == 0 ? permitted : excluded).AddRange(ReadSubtrees(subtrees));
        }

        var violation = names.CheckedTogether
            .Select(together => names.Check(permitted, excluded, together))
            .FirstOrDefault(found => found != 0);
        return violation != 0 ? violation
            : names.StopsAtUnsupportedEmailAddress ? UnsupportedNameSyntax
            : FindCommonNameViolation(permitted, excluded, names.OpenSslCommonNames);
    }

    // An excluded name outranks an otherName whose permitted subtree cannot be compared, as in CryptoAPI (BL-6011).
    // CryptoAPI compares no registeredID, x400Address or ediPartyName: one is unsupported whatever the subtrees,
    // and that bit joins whatever the other names earn (measured with X509Chain on Windows, BL-6107, BL-6128).
    private static int FindSchannelViolation(
        List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> excluded, List<(Asn1Tag Tag, byte[] Value)> names)
    {
        var comparable = names.Where(name => !UncomparableNameTags.Contains(name.Tag)).ToList();
        var permittedViolation = FindPermittedViolation(permitted, comparable);
        var violation = permittedViolation != NotPermitted && BreaksExcluded(excluded, comparable) ? Excluded : permittedViolation;
        return comparable.Count < names.Count ? violation | UnsupportedNameSyntax : violation;
    }

    private static int FindOpenSslViolationOfNames(
        List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> excluded, List<(Asn1Tag Tag, byte[] Value)> names) =>
        names.Select(name => FindOpenSslNameViolation(permitted, excluded, name)).FirstOrDefault(violation => violation != 0);

    // OpenSSL's nc_match takes the subtrees that apply to a name in order, the permitted ones first: the first
    // that matches it, or cannot be compared with it, decides (BL-6047).
    private static int FindOpenSslNameViolation(
        List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> excluded, (Asn1Tag Tag, byte[] Value) name)
    {
        var permittedAnswers = CompareForOpenSsl(permitted, name);
        var violation = FindDecidingAnswer(permittedAnswers) ?? (permittedAnswers.Any() ? NotPermitted : 0);
        if (violation != 0)
        {
            return violation;
        }

        var excludedAnswer = FindDecidingAnswer(CompareForOpenSsl(excluded, name));
        return excludedAnswer == 0 ? Excluded : excludedAnswer ?? 0;
    }

    // The first answer that is not "outside this subtree": 0 for a match, otherwise why it cannot be compared.
    private static int? FindDecidingAnswer(IEnumerable<int> answers) =>
        answers.Where(answer => answer != NotPermitted).Select(answer => (int?)answer).FirstOrDefault();

    // The answer of each subtree that applies to a name, each compared as it is asked for. A SmtpUTF8Mailbox
    // otherName is an email address to OpenSSL, so the rfc822Name subtrees apply to it and no otherName subtree does.
    private static IEnumerable<int> CompareForOpenSsl(List<(Asn1Tag Tag, byte[] Value)> subtrees, (Asn1Tag Tag, byte[] Value) name) =>
        IsSmtpUtf8Mailbox(name)
            ? subtrees.Where(subtree => subtree.Tag == EmailTag)
                .Select(subtree => OpenSslSmtpUtf8Mailbox.Compare(subtree.Value, ReadEncodedOtherName(name.Value).Value))
            : subtrees.Where(subtree => IsSameKind(subtree, name)).Select(subtree => CompareForOpenSsl(subtree, name));

    // OpenSSL can compare no other otherName with a subtree of its type-id (BL-6047), nor any registeredID,
    // x400Address or ediPartyName with a subtree of its kind (BL-6107, BL-6128).
    private static int CompareForOpenSsl((Asn1Tag Tag, byte[] Value) subtree, (Asn1Tag Tag, byte[] Value) name) =>
        name.Tag == OtherNameTag || UncomparableNameTags.Contains(name.Tag) ? UnsupportedConstraintType
        : name.Tag == EmailTag ? CompareEmailForOpenSsl(subtree.Value, name.Value)
        : IsWithin(name, subtree) ? 0
        : NotPermitted;

    // OpenSSL's nc_email, measured with openssl verify 3.5 (BL-6054, ADR-1451): a name with no '@' cannot be
    // compared, whatever the constraint. Latin-1 keeps every byte of the two distinct.
    private static int CompareEmailForOpenSsl(byte[] constraint, byte[] name)
    {
        var address = System.Text.Encoding.Latin1.GetString(name);
        var addressAt = address.LastIndexOf('@');
        if (addressAt < 0)
        {
            return UnsupportedNameSyntax;
        }

        return OpenSslEmailMatches(System.Text.Encoding.Latin1.GetString(constraint), address, addressAt) ? 0 : NotPermitted;
    }

    // A constraint starting '.' with no '@' matches the end of the address. Any other matches the host after the
    // address's last '@' ignoring case with what follows its own last '@' (all of it when it has none), and what
    // precedes that '@', if anything, must be the address's local part exactly. So an empty constraint matches
    // only an address with an empty host.
    private static bool OpenSslEmailMatches(string constraint, string address, int addressAt)
    {
        var constraintAt = constraint.LastIndexOf('@');
        if (constraintAt < 0 && constraint.StartsWith('.'))
        {
            return address.EndsWith(constraint, StringComparison.OrdinalIgnoreCase);
        }

        return (constraintAt <= 0 || address.AsSpan(0, addressAt).SequenceEqual(constraint.AsSpan(0, constraintAt)))
            && address.AsSpan(addressAt + 1).Equals(constraint.AsSpan(constraintAt + 1), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSmtpUtf8Mailbox((Asn1Tag Tag, byte[] Value) name) =>
        name.Tag == OtherNameTag && ReadEncodedOtherName(name.Value).TypeId == OpenSslSmtpUtf8Mailbox.TypeId;

    private static List<(Asn1Tag Tag, byte[] Value)> ReadSubtrees(AsnReader subtrees)
    {
        var read = new List<(Asn1Tag, byte[])>();
        while (subtrees.HasData)
        {
            var subtree = subtrees.ReadSequence();
            var tag = subtree.PeekTag();
            if (ConstrainedNameTags.Contains(tag))
            {
                read.Add((tag, ReadNameValue(subtree, tag)));
            }
        }

        return read;
    }

    private static int FindPermittedViolation(List<(Asn1Tag Tag, byte[] Value)> permitted, List<(Asn1Tag Tag, byte[] Value)> names) =>
        names.Select(name => FindPermittedViolation(permitted, name)).FirstOrDefault(violation => violation != 0);

    // A name is permitted when no subtree is of its kind or one matches it. CryptoAPI takes an otherName's
    // subtrees in order and stops, unsupported, at one whose value is not a character string (BL-6011).
    private static int FindPermittedViolation(List<(Asn1Tag Tag, byte[] Value)> permitted, (Asn1Tag Tag, byte[] Value) name)
    {
        // Permitted address subtrees of only the other family leave this name not permitted (BL-5433).
        var ofItsKind = permitted.Where(subtree => IsSameKind(subtree, name)).ToList();
        if (ofItsKind.Count == 0)
        {
            return 0;
        }

        var deciding = ofItsKind.FirstOrDefault(subtree => IsOtherNameWithoutText(subtree) || IsWithin(name, subtree));
        return deciding.Value is null ? NotPermitted : IsOtherNameWithoutText(deciding) ? UnsupportedNameSyntax : 0;
    }

    private static bool IsOtherNameWithoutText((Asn1Tag Tag, byte[] Value) subtree) =>
        subtree.Tag == OtherNameTag && ReadOtherName(subtree.Value).Text is null;

    // An otherName constrains only the otherNames of its own type-id.
    private static bool IsSameKind((Asn1Tag Tag, byte[] Value) subtree, (Asn1Tag Tag, byte[] Value) name) =>
        subtree.Tag == name.Tag && (subtree.Tag != OtherNameTag || ReadOtherName(subtree.Value).TypeId == ReadOtherName(name.Value).TypeId);

    // A constraint applies to a name of its kind, an address constraint only to its own family, and then must match.
    // The OpenSSL build compares rfc822Names itself (CompareEmailForOpenSsl) and never asks this about one.
    private static bool IsWithin((Asn1Tag Tag, byte[] Value) name, (Asn1Tag Tag, byte[] Value) subtree) =>
        IsSameKind(subtree, name)
        && (subtree.Tag != IpAddressTag || subtree.Value.Length == name.Value.Length * 2)
        && Matches(subtree.Tag, subtree.Value, name.Value);

    private static bool BreaksExcluded(List<(Asn1Tag Tag, byte[] Value)> excluded, List<(Asn1Tag Tag, byte[] Value)> names) =>
        names.Any(name => excluded.Any(subtree => IsWithin(name, subtree)));

    private static bool Matches(Asn1Tag tag, byte[] constraint, byte[] name) =>
        tag == OtherNameTag ? OtherNameMatches(constraint, name)
        : tag == DnsNameTag ? DnsMatches(System.Text.Encoding.ASCII.GetString(constraint), System.Text.Encoding.ASCII.GetString(name))
        : tag == IpAddressTag ? IpMatches(constraint, name)
        : tag == DirectoryNameTag ? DirectoryNameMatches(constraint, name)
        : tag == EmailTag ? SchannelEmailMatches(System.Text.Encoding.ASCII.GetString(constraint), System.Text.Encoding.ASCII.GetString(name))
        : UriMatches(System.Text.Encoding.ASCII.GetString(constraint), System.Text.Encoding.ASCII.GetString(name));

    // The two have one type-id; a value that is not a character string matches nothing.
    private static bool OtherNameMatches(byte[] constraint, byte[] name)
    {
        var (typeId, expected) = ReadOtherName(constraint);
        var actual = ReadOtherName(name).Text;
        return expected is not null && actual is not null && OtherNameTextMatches(typeId, expected, actual);
    }

    // CryptoAPI, measured (BL-6011), compares the text ignoring case: against the end of the name where
    // MatchesTheEndOfAnOtherName says so, otherwise as an rfc822Name constraint.
    private static bool OtherNameTextMatches(string typeId, string constraint, string name) =>
        MatchesTheEndOfAnOtherName(typeId, constraint, name)
            ? name.EndsWith(constraint, StringComparison.OrdinalIgnoreCase)
            : EmailMatches(constraint, name);

    // An empty constraint or one starting '.' or '@' does, and so does any constraint of an otherName other
    // than a User Principal Name when the name has no '@'.
    private static bool MatchesTheEndOfAnOtherName(string typeId, string constraint, string name) =>
        constraint.Length == 0 || ".@".Contains(constraint[0]) || (typeId != UserPrincipalNameOid && !name.Contains('@'));

    // A directoryName constraint matches a name that begins with the same relative names.
    internal static bool DirectoryNameMatches(byte[] constraint, byte[] name)
    {
        var constraintNames = new AsnReader(constraint, AsnEncodingRules.DER).ReadSequence();
        var nameNames = new AsnReader(name, AsnEncodingRules.DER).ReadSequence();
        while (constraintNames.HasData)
        {
            if (!nameNames.HasData || !RelativeNamesEqual(constraintNames.ReadSetOf(), nameNames.ReadSetOf()))
            {
                return false;
            }
        }

        return true;
    }

    // Attribute types are equal and values compare as RFC 5280 section 7.1 says: string type ignored, case folded, spaces folded.
    private static bool RelativeNamesEqual(AsnReader constraint, AsnReader name)
    {
        var constraintAttributes = ReadAttributes(constraint);
        var nameAttributes = ReadAttributes(name);
        return constraintAttributes.Count == nameAttributes.Count
            && constraintAttributes.All(attribute => nameAttributes.Contains(attribute));
    }

    private static List<(string Type, string Value)> ReadAttributes(AsnReader relativeName)
    {
        var attributes = new List<(string, string)>();
        while (relativeName.HasData)
        {
            var pair = relativeName.ReadSequence();
            var type = pair.ReadObjectIdentifier();
            attributes.Add((type, NormalisedValue(pair.ReadEncodedValue())));
        }

        return attributes;
    }

    private static string NormalisedValue(ReadOnlyMemory<byte> encoded)
    {
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        var tag = reader.PeekTag();
        if (tag.TagClass != TagClass.Universal || !StringTagValues.Contains(tag.TagValue))
        {
            return Convert.ToHexString(encoded.Span);
        }

        var text = ReadText(reader, tag);
        return string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    }

    // UniversalString is four bytes per character, big endian (UTF-32BE); every other type the reader decodes itself.
    private static string ReadText(AsnReader reader, Asn1Tag tag)
    {
        if (tag.TagValue != UniversalStringTagValue)
        {
            return reader.ReadCharacterString((UniversalTagNumber)tag.TagValue);
        }

        reader.TryReadPrimitiveCharacterStringBytes(tag, out var bytes);
        return new System.Text.UTF32Encoding(bigEndian: true, byteOrderMark: false).GetString(bytes.Span);
    }

    private const int UniversalStringTagValue = 28;

    private const int BmpStringTagValue = 30;

    // StringTagValues and NumericString and VisibleString, which a subject attribute may use too.
    private static readonly int[] CharacterStringTagValues = [12, 18, 19, 20, 22, 26, UniversalStringTagValue, BmpStringTagValue];

    // UTF8String, PrintableString, TeletexString, IA5String, UniversalString, BMPString.
    private static readonly int[] StringTagValues = [12, 19, 20, 22, UniversalStringTagValue, 30];

    // A constraint with an @ names one mailbox, otherwise a host, or with a leading dot the hosts below it.
    private static bool EmailMatches(string constraint, string name) =>
        constraint.Contains('@')
            ? name.Equals(constraint, StringComparison.OrdinalIgnoreCase)
            : HostMatches(constraint, name[(name.LastIndexOf('@') + 1)..]);

    // CryptoAPI, measured (BL-6046), compares an empty constraint, or one starting '@', with the end of the name.
    private static bool SchannelEmailMatches(string constraint, string name) =>
        constraint.Length == 0 || constraint[0] == '@'
            ? name.EndsWith(constraint, StringComparison.OrdinalIgnoreCase)
            : EmailMatches(constraint, name);

    private static bool UriMatches(string constraint, string name) =>
        Uri.TryCreate(name, UriKind.Absolute, out var uri) && HostMatches(constraint, uri.Host);

    private static bool HostMatches(string constraint, string host) =>
        constraint.StartsWith('.')
            ? host.EndsWith(constraint, StringComparison.OrdinalIgnoreCase)
            : host.Equals(constraint, StringComparison.OrdinalIgnoreCase);

    private static bool DnsMatches(string constraint, string name)
    {
        if (constraint.Length == 0 || name.Equals(constraint, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var suffix = constraint.StartsWith('.') ? constraint : "." + constraint;
        return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IpMatches(byte[] constraint, byte[] address)
    {
        var length = address.Length;
        return Enumerable.Range(0, length).All(i => (address[i] & constraint[length + i]) == (constraint[i] & constraint[length + i]));
    }
}
