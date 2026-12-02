using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Pins that the Schannel build applies a CA's name constraints to the names of the intermediate CAs
/// below it, not only to the server certificate's (BL-6209).
/// </summary>
[TestClass]
public sealed class CertificateNameConstraintsIntermediateNamesTests
{
    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateDnsNameExcluded_IsExcluded()
    {
        var constraints = Constraints(1, 2, System.Text.Encoding.ASCII.GetBytes("evil.test"));

        Assert.AreEqual(CertificateNameConstraints.Excluded, Find(constraints, "CN=mid", Dns("evil.test")));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateDnsNameAllowed_IsNotRefused()
    {
        var constraints = Constraints(1, 2, System.Text.Encoding.ASCII.GetBytes("evil.test"));

        Assert.AreEqual(0, Find(constraints, "CN=mid", Dns("good.test")));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateSubjectOutsidePermittedDirectoryName_IsNotPermitted()
    {
        var permittedDirectory = new X500DistinguishedName("O=Good").RawData;
        var constraints = Constraints(0, 4, permittedDirectory, explicitTag: true);

        Assert.AreEqual(CertificateNameConstraints.NotPermitted, Find(constraints, "CN=mid,O=Evil", Dns("good.test"), leafSubject: "CN=localhost,O=Good"));
        Assert.AreEqual(0, Find(constraints, "CN=mid,O=Good", Dns("good.test"), leafSubject: "CN=localhost,O=Good"));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateRegisteredId_IsUnsupportedNameSyntax()
    {
        var constraints = Constraints(1, 2, System.Text.Encoding.ASCII.GetBytes("evil.test"));
        var registeredId = new AsnWriter(AsnEncodingRules.DER);
        registeredId.WriteObjectIdentifier("1.2.3.4", new Asn1Tag(TagClass.ContextSpecific, 8));

        Assert.AreEqual(CertificateNameConstraints.UnsupportedNameSyntax, Find(constraints, "CN=mid", registeredId.Encode()));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateEmailSubjectAndCommonName_AreNotChecked()
    {
        var constraints = Constraints(1, 2, System.Text.Encoding.ASCII.GetBytes("evil.test"));

        Assert.AreEqual(0, Find(constraints, "CN=evil.test,E=ca@evil.test", Dns("good.test")));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateIpAddressExcluded_IsExcluded()
    {
        var constraints = Constraints(1, 7, [10, 0, 0, 0, 255, 0, 0, 0]);
        var address = new AsnWriter(AsnEncodingRules.DER);
        address.WriteOctetString([10, 1, 1, 1], new Asn1Tag(TagClass.ContextSpecific, 7));

        Assert.AreEqual(CertificateNameConstraints.Excluded, Find(constraints, "CN=mid", address.Encode()));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelIntermediateEmailNameExcluded_IsExcluded()
    {
        var constraints = Constraints(1, 1, System.Text.Encoding.ASCII.GetBytes("evil.test"));
        var email = new AsnWriter(AsnEncodingRules.DER);
        email.WriteCharacterString(UniversalTagNumber.IA5String, "ca@evil.test", new Asn1Tag(TagClass.ContextSpecific, 1));

        Assert.AreEqual(CertificateNameConstraints.Excluded, Find(constraints, "CN=mid", email.Encode()));
    }

    [TestMethod]
    public void FindViolationAmong_SchannelUnconstrainedChain_IsNotRefused()
    {
        using var root = Create("CN=Root", null, null, null);
        using var mid = Create("CN=mid", root, null, Dns("evil.test"));
        using var leaf = Create("CN=localhost", mid, null, Dns("localhost"), isAuthority: false);

        Assert.AreEqual(0, CertificateNameConstraints.FindViolationAmong([leaf, mid, root], matchesSchannelBuild: true));
    }

    private static int Find(byte[] constraints, string intermediateSubject, byte[] intermediateNames, string leafSubject = "CN=localhost")
    {
        using var root = Create("CN=Root", null, null, null);
        using var top = Create("CN=Top", root, constraints, null);
        using var mid = Create(intermediateSubject, top, null, intermediateNames);
        using var leaf = Create(leafSubject, mid, null, Dns("localhost"), isAuthority: false);
        return CertificateNameConstraints.FindViolationAmong([leaf, mid, top, root], matchesSchannelBuild: true);
    }

    private static byte[] Dns(string name)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteCharacterString(UniversalTagNumber.IA5String, name, new Asn1Tag(TagClass.ContextSpecific, 2));
        return writer.Encode();
    }

    // nameConstraints holding one subtree of one name kind, permitted (0) or excluded (1).
    private static byte[] Constraints(int subtreesTag, int nameTag, byte[] name, bool explicitTag = false)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, subtreesTag, true)))
        using (writer.PushSequence())
        {
            if (explicitTag)
            {
                using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, nameTag, true)))
                {
                    writer.WriteEncodedValue(name);
                }
            }
            else
            {
                writer.WriteOctetString(name, new Asn1Tag(TagClass.ContextSpecific, nameTag));
            }
        }

        return writer.Encode();
    }

    private static X509Certificate2 Create(string subject, X509Certificate2? issuer, byte[]? constraints, byte[]? names, bool isAuthority = true)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isAuthority, false, 0, true));
        if (constraints is not null)
        {
            request.CertificateExtensions.Add(new X509Extension("2.5.29.30", constraints, true));
        }

        if (names is not null)
        {
            var list = new AsnWriter(AsnEncodingRules.DER);
            using (list.PushSequence())
            {
                list.WriteEncodedValue(names);
            }

            request.CertificateExtensions.Add(new X509Extension("2.5.29.17", list.Encode(), false));
        }

        var notBefore = issuer is null ? DateTimeOffset.UtcNow.AddDays(-1) : new DateTimeOffset(issuer.NotBefore);
        var notAfter = issuer is null ? notBefore.AddDays(7) : new DateTimeOffset(issuer.NotAfter);
        if (issuer is null)
        {
            return request.CreateSelfSigned(notBefore, notAfter);
        }

        using var signed = request.Create(issuer, notBefore, notAfter, RandomNumberGenerator.GetBytes(8));
        return signed.CopyWithPrivateKey(key);
    }
}
