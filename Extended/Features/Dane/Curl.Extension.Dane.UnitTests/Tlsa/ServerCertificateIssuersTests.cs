using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// <see cref="ServerCertificateIssuers" /> with generated certificates: only a sent certificate on a certification
/// path of the server's own is one a trust anchor record may match (RFC 6698 section 2.1.1, EXT-266).
/// </summary>
[TestClass]
public sealed class ServerCertificateIssuersTests
{
    private const string ServerName = "example.com";

    private static readonly DateTimeOffset Now = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly X509Extension MalformedBasicConstraints = new("2.5.29.19", [0x30, 0x05], true);

    [TestMethod]
    public void Among_AChainInOrder_IsEveryIssuerNearestFirst()
    {
        Issued root = Issued.SelfSigned("CN=Root", Ca());
        Issued intermediate = root.Issue("CN=Intermediate", Ca());
        Issued leaf = intermediate.Issue("CN=example.com");

        AssertIssuers([intermediate, root], leaf, intermediate, root);
    }

    [TestMethod]
    public void Among_AChainOutOfOrder_IsEveryIssuerNearestFirst()
    {
        Issued root = Issued.SelfSigned("CN=Root", Ca());
        Issued intermediate = root.Issue("CN=Intermediate", Ca());
        Issued leaf = intermediate.Issue("CN=example.com");

        AssertIssuers([intermediate, root], leaf, root, intermediate);
    }

    [TestMethod]
    public void Among_AnUnrelatedCaSentBesideTheChain_LeavesItOut_Ext266()
    {
        Issued ca = Issued.SelfSigned("CN=Impostor CA", Ca());
        Issued leaf = ca.Issue("CN=example.com");
        Issued unrelatedRoot = Issued.SelfSigned("CN=Root", Ca());
        Issued unrelatedIntermediate = unrelatedRoot.Issue("CN=Intermediate", Ca());

        AssertIssuers([ca], leaf, unrelatedIntermediate, ca, unrelatedRoot);
    }

    [TestMethod]
    public void Among_ACaOfTheIssuersNameWithAnotherKey_LeavesItOut()
    {
        Issued leaf = Issued.SelfSigned("CN=CA", Ca()).Issue("CN=example.com");
        Issued sameName = Issued.SelfSigned("CN=CA", Ca());

        AssertIssuers([], leaf, sameName);
    }

    [TestMethod]
    public void Among_TwoCertificatesOfTheIssuersKey_IsBoth()
    {
        Issued root = Issued.SelfSigned("CN=Root", Ca());
        Issued intermediate = root.Issue("CN=Intermediate", Ca());
        Issued crossSigned = Issued.SelfSigned("CN=Other root", Ca()).Reissue(intermediate, Ca());
        Issued leaf = intermediate.Issue("CN=example.com");

        AssertIssuers([intermediate, crossSigned, root], leaf, intermediate, crossSigned, root);
    }

    [TestMethod]
    public void Among_AnIssuerThatIsNoCa_LeavesItOut()
    {
        Issued notCa = Issued.SelfSigned("CN=Not a CA", new X509BasicConstraintsExtension(false, false, 0, true));
        Issued unstated = Issued.SelfSigned("CN=Unstated");

        AssertIssuers([], notCa.Issue("CN=example.com"), notCa);
        AssertIssuers([], unstated.Issue("CN=example.com"), unstated);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // macOS loads no certificate holding these bytes.
    public void Among_AnIssuerWhoseBasicConstraintsDoNotParse_LeavesItOut()
    {
        Issued malformed = Issued.SelfSigned("CN=Malformed", MalformedBasicConstraints);

        AssertIssuers([], malformed.Issue("CN=example.com"), malformed);
    }

    [TestMethod]
    [DataRow(X509KeyUsageFlags.KeyCertSign, 1)]
    [DataRow(X509KeyUsageFlags.CrlSign, 0)]
    public void Among_AnIssuerWithAKeyUsage_NeedsCertificateSigning(X509KeyUsageFlags usage, int expected)
    {
        Issued ca = Issued.SelfSigned("CN=CA", Ca(), new X509KeyUsageExtension(usage, true));

        Assert.HasCount(expected, ServerCertificateIssuers.Among([ca.Issue("CN=example.com").Der, ca.Der], ServerName, Now));
    }

    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(0, 1)]
    public void Among_ARootWithAPathLength_NeedsRoomForTheIntermediatesBelowIt(int pathLength, int expected)
    {
        Issued root = Issued.SelfSigned("CN=Root", new X509BasicConstraintsExtension(true, true, pathLength, true));
        Issued intermediate = root.Issue("CN=Intermediate", Ca());
        Issued leaf = intermediate.Issue("CN=example.com");

        Assert.HasCount(expected, ServerCertificateIssuers.Among([leaf.Der, intermediate.Der, root.Der], ServerName, Now));
    }

    [TestMethod]
    [DataRow(-31, 0)]
    [DataRow(-29, 1)]
    [DataRow(29, 1)]
    [DataRow(31, 0)]
    public void Among_AnIssuerOutOfDate_LeavesItOut(int daysFromNow, int expected)
    {
        Issued ca = Issued.SelfSigned("CN=CA", Ca());

        Assert.HasCount(expected, ServerCertificateIssuers.Among([ca.Issue("CN=example.com").Der, ca.Der], ServerName, Now.AddDays(daysFromNow)));
    }

    [TestMethod]
    public void Among_BytesThatAreNoCertificate_LeavesThemOut()
    {
        Issued ca = Issued.SelfSigned("CN=CA", Ca());

        Assert.HasCount(1, ServerCertificateIssuers.Among([ca.Issue("CN=example.com").Der, [1, 2, 3], ca.Der], ServerName, Now));
    }

    [TestMethod]
    public void Among_NoCertificates_IsEmpty()
    {
        Assert.IsEmpty(ServerCertificateIssuers.Among([], ServerName, Now));
    }

    private static X509BasicConstraintsExtension Ca() => new(true, false, 0, true);

    private static void AssertIssuers(Issued[] expected, params Issued[] chain)
    {
        IReadOnlyList<byte[]> issuers = ServerCertificateIssuers.Among([.. chain.Select(certificate => certificate.Der)], ServerName, Now);

        CollectionAssert.AreEqual(expected.Select(certificate => certificate.Der).ToArray(), issuers.ToArray());
    }

    // A certificate valid 30 days either side of Now, and the key it certifies.
    private sealed record Issued(X500DistinguishedName Subject, byte[] Der, ECDsa Key)
    {
        public static Issued SelfSigned(string subject, params X509Extension[] extensions)
        {
            ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var name = new X500DistinguishedName(subject);
            return new Issued(name, Certify(name, key, name, key, extensions), key);
        }

        public Issued Issue(string subject, params X509Extension[] extensions)
        {
            ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var name = new X500DistinguishedName(subject);
            return new Issued(name, Certify(name, key, Subject, Key, extensions), key);
        }

        public Issued Reissue(Issued other, params X509Extension[] extensions) =>
            other with { Der = Certify(other.Subject, other.Key, Subject, Key, extensions) };

        private static byte[] Certify(X500DistinguishedName subject, ECDsa key, X500DistinguishedName issuer, ECDsa issuerKey, X509Extension[] extensions)
        {
            var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
            foreach (X509Extension extension in extensions)
            {
                request.CertificateExtensions.Add(extension);
            }

            using X509Certificate2 certificate = request.Create(
                issuer, X509SignatureGenerator.CreateForECDsa(issuerKey), Now.AddDays(-30), Now.AddDays(30), RandomNumberGenerator.GetBytes(8));
            return certificate.RawData;
        }
    }
}
