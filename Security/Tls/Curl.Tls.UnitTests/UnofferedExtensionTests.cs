using System.Collections.Frozen;

using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// An extension the server sends that the client did not offer: refused, unless <see cref="Tls13ClientSettings.RecognisedExtensions" />
/// says the TLS library matched does not know it (BL-7282, ADR-1895).
/// </summary>
[TestClass]
public sealed class UnofferedExtensionTests
{
    private const TlsExtensionType Unknown = (TlsExtensionType)0xFE00;

    private static readonly FrozenSet<TlsExtensionType> KnowsEarlyDataAndStaples = new[] { TlsExtensionType.EarlyData, TlsExtensionType.StatusRequest }.ToFrozenSet();

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Unknown, true, false, DisplayName = "unknown")]
    [DataRow(Unknown, false, true, DisplayName = "unknown, no list")]
    [DataRow(TlsExtensionType.EarlyData, true, true, DisplayName = "early_data, known")]
    [DataRow(TlsExtensionType.EarlyData, false, true, DisplayName = "early_data, no list")]
    [DataRow(TlsExtensionType.Padding, true, false, DisplayName = "padding, unknown, forbidden here otherwise")]
    [DataRow(TlsExtensionType.Padding, false, true, DisplayName = "padding, no list")]
    [DataRow(TlsExtensionType.EncryptedClientHello, true, false, DisplayName = "encrypted_client_hello, unknown, so not read as retry_configs")]
    public void InEncryptedExtensions_IsPassedOverOnlyWhenNotRecognised(TlsExtensionType type, bool hasList, bool refused)
    {
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { AddedEncryptedExtensions = [new TlsExtension(type, [])] };

        AssertRefused(refused, Run(hasList, server));
    }

    [TestMethod]
    [DataRow(Unknown, true, false, DisplayName = "unknown")]
    [DataRow(Unknown, false, true, DisplayName = "unknown, no list")]
    [DataRow(TlsExtensionType.StatusRequest, true, true, DisplayName = "a staple, known")]
    public void BesideTheCertificate_IsPassedOverOnlyWhenNotRecognised(TlsExtensionType type, bool hasList, bool refused)
    {
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { LeafExtensions = [new TlsExtension(type, [])] };

        AssertRefused(refused, Run(hasList, server));
    }

    // Extensions the client offers, in messages RFC 8446 section 4.2 does not specify them for; the last is known but not offered.
    [TestMethod]
    [DataRow(TlsExtensionType.SupportedVersions, true, true, true)]
    [DataRow(TlsExtensionType.EcPointFormats, true, false, true)]
    [DataRow(TlsExtensionType.SupportedGroups, false, true, true)]
    [DataRow(TlsExtensionType.SupportedGroups, false, false, true)]
    [DataRow(TlsExtensionType.EarlyData, false, true, true)]
    [DataRow(TlsExtensionType.EarlyData, false, false, false)]
    public void WhereItIsNotSpecified_IsAnIllegalParameter(TlsExtensionType type, bool inEncryptedExtensions, bool hasList, bool misplaced)
    {
        TlsExtension[] sent = [new TlsExtension(type, [])];
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { AddedEncryptedExtensions = inEncryptedExtensions ? sent : [], LeafExtensions = inEncryptedExtensions ? [] : sent };

        Tls13HandshakeOutput output = Run(hasList, server);

        Assert.AreEqual(misplaced ? TlsAlertDescription.IllegalParameter : TlsAlertDescription.UnsupportedExtension, output.Failure!.Alert);
        Assert.AreEqual(misplaced, output.Failure.ExtensionMisplaced);
    }

    // An extension the client offered is read, whether the list names it or not.
    [TestMethod]
    public void AnOfferedExtensionNotRecognised_IsStillRead()
    {
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { ApplicationProtocol = "h2" };
        Tls13ClientSettings settings = HandshakeDriver.DefaultSettings with { ApplicationProtocols = ["h2"], RecognisedExtensions = KnowsEarlyDataAndStaples };
        using Tls13ClientHandshake client = HandshakeDriver.Client(settings);

        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server);

        Assert.IsTrue(output.IsComplete, $"{output.Failure}");
        Assert.AreEqual("h2", client.ApplicationProtocol);
    }

    private Tls13HandshakeOutput Run(bool hasList, Tls13TestServer server)
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client(HandshakeDriver.DefaultSettings with { RecognisedExtensions = hasList ? KnowsEarlyDataAndStaples : null });
        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server);
        TestDiagnostics.For(TestContext).Act("failure", output.Failure);
        return output;
    }

    private static void AssertRefused(bool refused, Tls13HandshakeOutput output)
    {
        Assert.AreEqual(!refused, output.IsComplete, $"{output.Failure}");
        Assert.AreEqual(refused, output.Failure is not null);
    }
}
