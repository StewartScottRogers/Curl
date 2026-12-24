using Curl.Cryptography;
using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// The X25519MLKEM768 key share against published vectors: NIST's ACVP ML-KEM-768 decapsulation tests (the file
/// <c>Curl.Cryptography.UnitTests</c> pins <see cref="MlKem" /> to) and RFC 7748 section 6.1's X25519 exchange, joined as
/// draft-ietf-tls-ecdhe-mlkem joins them, ML-KEM first in every value.
/// </summary>
[TestClass]
public sealed class X25519MlKem768PublishedVectorTests
{
    private const string AlicePrivateKey = "77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a";
    private const string AlicePublicKey = "8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a";
    private const string BobPublicKey = "de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f";
    private const string AliceAndBobSharedSecret = "4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742";

    // FIPS 203 section 7.1: a decapsulation key is the 1152-byte secret vector, the encapsulation key, its hash and z.
    private const int EncapsulationKeyOffset = 1152;

    private const int EncapsulationKeyLength = 1184;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void TheClientsShareIsTheEncapsulationKeyThenTheX25519Key()
    {
        Dictionary<string, string> vector = AcvpVector("decapsulation 86");
        using X25519MlKem768KeyShare share = Share(vector);
        byte[] encapsulationKey = Convert.FromHexString(vector["dk"])[EncapsulationKeyOffset..(EncapsulationKeyOffset + EncapsulationKeyLength)];

        string expected = Convert.ToHexStringLower(encapsulationKey) + AlicePublicKey;
        string actual = Convert.ToHexStringLower(share.PublicKey);

        Diagnostics.Diff("client share", expected, actual);
        Assert.AreEqual(expected, actual);
        Assert.AreEqual(TlsNamedGroup.X25519MlKem768, share.Entry.Group);
    }

    [TestMethod]
    [DataRow("decapsulation 86", "valid decapsulation", DisplayName = "the ciphertext the vector's server sent")]
    [DataRow("decapsulation 88", "modified ciphertext", DisplayName = "a changed ciphertext, giving FIPS 203's rejection key")]
    public void TheSharedSecretIsTheMlKemSecretThenTheX25519One(string caseName, string reason)
    {
        Dictionary<string, string> vector = AcvpVector(caseName);
        using X25519MlKem768KeyShare share = Share(vector);
        Assert.AreEqual(reason, vector["reason"]);

        string actual = Convert.ToHexString(share.ComputeSharedSecret(Convert.FromHexString(vector["c"] + BobPublicKey))!);

        string expected = vector["k"] + AliceAndBobSharedSecret.ToUpperInvariant();
        Diagnostics.Diff("shared secret", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void AServerShareWithOneBitChangedInEitherHalfGivesAnotherSecret()
    {
        Dictionary<string, string> vector = AcvpVector("decapsulation 86");
        using X25519MlKem768KeyShare share = Share(vector);
        byte[] serverShare = Convert.FromHexString(vector["c"] + BobPublicKey);
        byte[] secret = share.ComputeSharedSecret(serverShare)!;

        foreach (int changedByte in new[] { 0, 1087, 1088, 1118 })
        {
            byte[] changed = [.. serverShare];
            changed[changedByte] ^= 0x01;

            byte[] other = share.ComputeSharedSecret(changed)!;

            Diagnostics.Assert($"secret differs with byte {changedByte} changed", true, !other.SequenceEqual(secret));
            CollectionAssert.AreNotEqual(secret, other);
        }
    }

    [TestMethod]
    public void AServerShareOfTheWrongLengthOrWithAZeroX25519KeyIsRefused()
    {
        Dictionary<string, string> vector = AcvpVector("decapsulation 86");
        using X25519MlKem768KeyShare share = Share(vector);
        byte[] ciphertext = Convert.FromHexString(vector["c"]);
        byte[] bob = Convert.FromHexString(BobPublicKey);

        foreach (byte[] refused in new byte[][] { [], bob, ciphertext, [.. ciphertext, .. bob[..^1]], [.. ciphertext, .. bob, 0], [.. ciphertext, .. new byte[32]] })
        {
            byte[]? secret = share.ComputeSharedSecret(refused);

            Diagnostics.Assert($"secret from {refused.Length} bytes", "null", secret is null ? "null" : "a secret");
            Assert.IsNull(secret);
        }
    }

    private static X25519MlKem768KeyShare Share(Dictionary<string, string> vector) =>
        new(MlKem.ImportDecapsulationKey(MlKemParameterSet.MlKem768, Convert.FromHexString(vector["dk"])), Convert.FromHexString(AlicePrivateKey));

    // The "name = value" lines of one case of the ACVP file.
    private static Dictionary<string, string> AcvpVector(string caseName)
    {
        using Stream stream = typeof(X25519MlKem768PublishedVectorTests).Assembly.GetManifestResourceStream("KnownAnswers.ml-kem-acvp-fips203-selected.txt")!;
        using StreamReader reader = new(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n")
            .Split("\n\n")
            .Single(block => block.StartsWith($"case = {caseName}\n", StringComparison.Ordinal))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(" = ", 2))
            .ToDictionary(parts => parts[0], parts => parts[1]);
    }
}
