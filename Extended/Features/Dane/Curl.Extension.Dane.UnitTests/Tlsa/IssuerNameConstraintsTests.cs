using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Extension.Dane.Wire;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// Pins that a trust anchor record (TLSA usage 0 or 2) matches only through issuers allowed to vouch for the server:
/// name constraints (RFC 5280 section 4.2.1.10), extended key usage and critical extensions (BL-7225, ADR-1821). Each
/// case is an anchor, a sub-CA it issued with the extension under test, and the server certificate that sub-CA issued.
/// </summary>
[TestClass]
public sealed class IssuerNameConstraintsTests
{
    private const string Host = "www.good.test";

    private static readonly DateTimeOffset Now = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Asn1Tag Dns = new(TagClass.ContextSpecific, 2);
    private static readonly Asn1Tag Ip = new(TagClass.ContextSpecific, 7);

    [TestMethod]
    [DataRow((byte)0)]
    [DataRow((byte)2)]
    public void Match_AnAnchorReachedThroughASubCaConstrainedToOtherNames_IsNoMatch(byte usage) =>
        Assert.AreEqual(TlsaMatchResult.NoMatch, MatchAnchor(usage, Host, Names([Host]), Permitting("other.test")));

    [TestMethod]
    [DataRow((byte)0)]
    [DataRow((byte)2)]
    public void Match_AnAnchorReachedThroughASubCaConstrainedToTheServersNames_IsMatch(byte usage) =>
        Assert.AreEqual(TlsaMatchResult.Match, MatchAnchor(usage, Host, Names([Host]), Permitting("good.test")));

    // A common name is no alternative name, so only the server's name is there for the constraints to apply to.
    [TestMethod]
    [DataRow("good.test", TlsaMatchResult.Match)]
    [DataRow("other.test", TlsaMatchResult.NoMatch)]
    public void Match_AServerCertificateNamingTheServerOnlyInItsCommonName_HoldsTheServersNameToTheConstraints(string permitted, TlsaMatchResult expected) =>
        Assert.AreEqual(expected, MatchAnchor(2, Host, null, Permitting(permitted), "CN=" + Host));

    [TestMethod]
    [DataRow("good.test", Host, true)]
    [DataRow("GOOD.test", Host, true)]
    [DataRow(Host, Host, true)]
    [DataRow("", Host, true)]
    [DataRow(".good.test", Host, true)]
    [DataRow("good.test", "*.good.test", true)]
    [DataRow(".www.good.test", Host, false)]
    [DataRow("ood.test", Host, false)]
    [DataRow("a.www.good.test", Host, false)]
    [DataRow(".", Host, false)]
    [DataRow("good..test", Host, false)]
    [DataRow("good.test\0", Host, false)]
    [DataRow("good.test", "www.good.test.", false)]
    [DataRow("good.test", "", false)]
    [DataRow("good.test", "*.", false)]
    [DataRow("good.test", "w*.good.test", false)]
    [DataRow("good.test", "b\u00fc.good.test", false)]
    public void Match_ASubCaPermittedADomain_MatchesOnlyWhenEveryNameIsWithinIt(string permitted, string certificateName, bool matches) =>
        AssertMatches(matches, NamesWithTheServers(certificateName), Permitting(permitted));

    [TestMethod]
    [DataRow("other.test", Host, true)]
    [DataRow("a.good.test", Host, true)]
    [DataRow("good.test", Host, false)]
    [DataRow(".good.test", Host, false)]
    [DataRow(".www.good.test", Host, false)]
    [DataRow("", Host, false)]
    [DataRow("bad.good.test", "*.good.test", false)]
    [DataRow("good..test", Host, false)]
    public void Match_ASubCaExcludedADomain_MatchesOnlyWhenNoNameTouchesIt(string excluded, string certificateName, bool matches) =>
        AssertMatches(matches, NamesWithTheServers(certificateName), Constraints([], [(Dns, Encoding.ASCII.GetBytes(excluded))]));

    [TestMethod]
    public void Match_ASubCaWithSeveralPermittedDomains_NeedsOnlyOneOfThemForEachName()
    {
        X509Extension constraints = Constraints([(Dns, "good.test"u8.ToArray()), (Dns, "other.test"u8.ToArray())], []);

        AssertMatches(true, Names([Host, "x.other.test"]), constraints);
        AssertMatches(false, Names([Host, "x.third.test"]), constraints);
    }

    [TestMethod]
    [DataRow("192.0.2.9", true)]
    [DataRow("192.0.3.9", false)]
    [DataRow("2001:db8::1", false)]
    public void Match_ASubCaPermittedANetwork_MatchesOnlyWhenEveryAddressIsWithinIt(string address, bool matches) =>
        AssertMatches(matches, Names([Host], IPAddress.Parse(address)), Constraints([(Ip, [192, 0, 2, 0, 255, 255, 255, 0])], []));

    [TestMethod]
    [DataRow("192.0.2.9", false)]
    [DataRow("192.0.3.9", true)]
    [DataRow("2001:db8::1", true)]
    public void Match_ASubCaExcludedANetwork_MatchesOnlyWhenNoAddressIsWithinIt(string address, bool matches) =>
        AssertMatches(matches, Names([Host], IPAddress.Parse(address)), Constraints([], [(Ip, [192, 0, 2, 0, 255, 255, 255, 0])]));

    [TestMethod]
    [DataRow("2001:db8::1", true)]
    [DataRow("2001:db9::1", false)]
    [DataRow("192.0.2.9", false)]
    public void Match_ASubCaPermittedAnIpv6Network_MatchesOnlyWhenEveryAddressIsWithinIt(string address, bool matches)
    {
        byte[] mask = [255, 255, 255, 255, .. new byte[12]];
        AssertMatches(matches, Names([Host], IPAddress.Parse(address)), Constraints([(Ip, [.. IPAddress.Parse("2001:db8::").GetAddressBytes(), .. mask])], []));
    }

    [TestMethod]
    public void Match_AnAddressConstraintThatIsNoAddressAndMask_IsNoMatch() =>
        AssertMatches(false, Names([Host]), Constraints([], [(Ip, [192, 0, 2, 0])]));

    [TestMethod]
    public void Match_NamesWithAHyphenAndAnUnderscore_AreCompared() =>
        Assert.AreEqual(TlsaMatchResult.Match, MatchAnchor(2, "www.a-b_c.test", Names(["www.a-b_c.test"]), Permitting("a-b_c.test")));

    // rfc822Name and URI (tags 1 and 6) as strings, directoryName (tag 4) as an empty Name.
    [TestMethod]
    [DataRow(1)]
    [DataRow(6)]
    [DataRow(4)]
    public void Match_AConstraintOfAFormNotEvaluated_IsNoMatch(int tagNumber)
    {
        AsnWriter directoryName = new(AsnEncodingRules.DER);
        directoryName.WriteEncodedValue([0x30, 0x00]);
        bool isDirectoryName = tagNumber == 4;
        Asn1Tag tag = new(TagClass.ContextSpecific, tagNumber, isDirectoryName);

        AssertMatches(false, Names([Host]), Constraints([(tag, isDirectoryName ? directoryName.Encode() : "good.test"u8.ToArray())], []));
    }

    [TestMethod]
    public void Match_AConstraintWithAMinimum_IsNoMatch() =>
        AssertMatches(false, Names([Host]), Constraints([(Dns, "good.test"u8.ToArray())], [], minimum: 1));

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // macOS loads no certificate holding these bytes.
    [DataRow(new byte[] { 0x30, 0x05 })]
    [DataRow(new byte[] { 0x30, 0x02, 0x05, 0x00 })]
    [DataRow(new byte[] { 0x30, 0x07, 0xA0, 0x05, 0x30, 0x03, 0x02, 0x01, 0x05 })]
    public void Match_NameConstraintsThatDoNotRead_IsNoMatch(byte[] encoded) =>
        AssertMatches(false, Names([Host]), new X509Extension("2.5.29.30", encoded, true));

    [TestMethod]
    public void Match_ConstraintsNotMarkedCritical_AreEvaluatedToo() =>
        AssertMatches(false, Names([Host]), new X509Extension("2.5.29.30", Permitting("other.test").RawData, false));

    [TestMethod]
    public void Match_AlternativeNamesOfOtherKinds_AreIgnored()
    {
        SubjectAlternativeNameBuilder names = new();
        names.AddEmailAddress("a@other.test");
        names.AddDnsName(Host);

        AssertMatches(true, names.Build(), Permitting("good.test"));
    }

    [TestMethod]
    public void Match_AHostNameWithATrailingDot_IsComparedWithoutIt() =>
        Assert.AreEqual(TlsaMatchResult.Match, MatchAnchor(2, Host + ".", Names([Host]), Permitting("good.test")));

    [TestMethod]
    [DataRow("1.3.6.1.5.5.7.3.1", true)]
    [DataRow("2.5.29.37.0", true)]
    [DataRow("1.3.6.1.5.5.7.3.2", false)]
    public void Match_ASubCaWithAnExtendedKeyUsage_NeedsServerAuthentication(string usage, bool matches) =>
        AssertMatches(matches, Names([Host]), new X509EnhancedKeyUsageExtension([new Oid(usage)], false));

    // An OID no standard names, and policyConstraints with requireExplicitPolicy 0.
    [TestMethod]
    [DataRow("1.2.3.4.5", true, false)]
    [DataRow("1.2.3.4.5", false, true)]
    [DataRow("2.5.29.36", true, false)]
    public void Match_ASubCaWithAnExtensionNotEvaluated_IsNoMatchOnlyWhenItIsCritical(string oid, bool critical, bool matches) =>
        AssertMatches(matches, Names([Host]), new X509Extension(oid, [0x30, 0x03, 0x80, 0x01, 0x00], critical));

    // The server's own name comes first, so the certificate names the server and the other name reaches the constraints.
    private static X509Extension NamesWithTheServers(string certificateName) =>
        Names(certificateName == Host ? [Host] : [Host, certificateName]);

    private static void AssertMatches(bool matches, X509Extension serverNames, X509Extension onSubCa) =>
        Assert.AreEqual(matches ? TlsaMatchResult.Match : TlsaMatchResult.NoMatch, MatchAnchor(2, Host, serverNames, onSubCa));

    // Matches a record of the anchor's key with the chain the server sends: its certificate, the sub-CA and the anchor.
    private static TlsaMatchResult MatchAnchor(byte usage, string host, X509Extension? serverNames, X509Extension onSubCa, string serverSubject = "CN=server")
    {
        using ECDsa anchorKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using ECDsa subCaKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using ECDsa serverKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        X509BasicConstraintsExtension ca = new(true, false, 0, true);
        byte[] anchor = Certify("CN=Anchor", anchorKey, "CN=Anchor", anchorKey, ca);
        byte[] subCa = Certify("CN=Sub-CA", subCaKey, "CN=Anchor", anchorKey, ca, onSubCa);
        byte[] server = Certify(serverSubject, serverKey, "CN=Sub-CA", subCaKey, serverNames is null ? [] : [serverNames]);

        return TlsaCertificateMatcher.Match([server, subCa, anchor], [new TlsaRecordData(usage, 1, 0, anchorKey.ExportSubjectPublicKeyInfo())], host, Now);
    }

    private static byte[] Certify(string subject, ECDsa key, string issuer, ECDsa issuerKey, params X509Extension[] extensions)
    {
        CertificateRequest request = new(subject, key, HashAlgorithmName.SHA256);
        foreach (X509Extension extension in extensions)
        {
            request.CertificateExtensions.Add(extension);
        }

        using X509Certificate2 certificate = request.Create(
            new X500DistinguishedName(issuer), X509SignatureGenerator.CreateForECDsa(issuerKey), Now.AddDays(-30), Now.AddDays(30), RandomNumberGenerator.GetBytes(8));
        return certificate.RawData;
    }

    // Written by hand, since SubjectAlternativeNameBuilder refuses the malformed names.
    private static X509Extension Names(string[] dnsNames, params IPAddress[] addresses)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            foreach (string name in dnsNames)
            {
                writer.WriteOctetString(Encoding.Latin1.GetBytes(name), Dns);
            }

            foreach (IPAddress address in addresses)
            {
                writer.WriteOctetString(address.GetAddressBytes(), Ip);
            }
        }

        return new X509Extension("2.5.29.17", writer.Encode(), false);
    }

    private static X509Extension Permitting(string domain) => Constraints([(Dns, Encoding.ASCII.GetBytes(domain))], []);

    private static X509Extension Constraints((Asn1Tag Tag, byte[] Value)[] permitted, (Asn1Tag Tag, byte[] Value)[] excluded, int? minimum = null)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            WriteSubtrees(writer, 0, permitted, minimum);
            WriteSubtrees(writer, 1, excluded, minimum);
        }

        return new X509Extension("2.5.29.30", writer.Encode(), true);
    }

    private static void WriteSubtrees(AsnWriter writer, int tagNumber, (Asn1Tag Tag, byte[] Value)[] subtrees, int? minimum)
    {
        if (subtrees.Length == 0)
        {
            return;
        }

        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, tagNumber, true)))
        {
            foreach ((Asn1Tag tag, byte[] value) in subtrees)
            {
                using (writer.PushSequence())
                {
                    WriteName(writer, tag, value);
                    if (minimum is { } least)
                    {
                        writer.WriteInteger(least, new Asn1Tag(TagClass.ContextSpecific, 0));
                    }
                }
            }
        }
    }

    // A directoryName is explicitly tagged; every other form here is the bare octets.
    private static void WriteName(AsnWriter writer, Asn1Tag tag, byte[] value)
    {
        if (!tag.IsConstructed)
        {
            writer.WriteOctetString(value, tag);
            return;
        }

        using (writer.PushSequence(tag))
        {
            writer.WriteEncodedValue(value);
        }
    }
}
