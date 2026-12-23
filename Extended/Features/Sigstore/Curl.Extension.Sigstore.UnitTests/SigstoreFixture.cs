using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>
/// A stand-in Fulcio: a self-signed CA, and signing certificates it issues as Fulcio's certificate specification
/// describes them (an e-mail or URI subject alternative name, the issuer extensions, the code-signing usage, ten
/// minutes of validity), with Sigstore bundles over an artifact signed by their keys and logged by a stand-in Rekor v1
/// log, whose key signs each entry's timestamp and the checkpoint of a tree of two entries that holds it second.
/// </summary>
internal sealed class SigstoreFixture : IDisposable
{
    public const string Email = "signer@example.com";
    public const string Workflow = "https://github.com/example/project/.github/workflows/release.yml@refs/heads/main";
    public const string Issuer = "https://accounts.example.com";

    public const string LogName = "rekor.example.com";

    /// <summary>The hash of the tree's first entry, the sibling of every logged one.</summary>
    private static readonly byte[] FirstLeafHash = SHA256.HashData([0, .. "another entry"u8]);

    public static readonly DateTimeOffset IssuedAt = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ECDsa rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private readonly ECDsa logKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public SigstoreFixture()
    {
        CertificateRequest request = new("CN=sigstore-test-root", rootKey, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        Root = request.CreateSelfSigned(IssuedAt.AddYears(-1), IssuedAt.AddYears(5));
    }

    public X509Certificate2 Root { get; }

    public byte[] LogPublicKey => logKey.ExportSubjectPublicKeyInfo();

    public byte[] LogId => SHA256.HashData(LogPublicKey);

    /// <summary>Gets a trusted root holding this Fulcio and this log, and no timestamp authority.</summary>
    public SigstoreTrustedRoot TrustedRoot => new([new([Root], ValidityPeriod.Always)], [new(LogId, LogPublicKey, ValidityPeriod.Always, LogName)], [], []);

    /// <summary>Writes <see cref="TrustedRoot" /> as <c>trusted_root.json</c>.</summary>
    public string TrustedRootJson => $$"""
        {
          "mediaType": "application/vnd.dev.sigstore.trustedroot+json;version=0.1",
          "tlogs": [ { "baseUrl": "https://{{LogName}}/", "publicKey": { "rawBytes": "{{Convert.ToBase64String(LogPublicKey)}}", "validFor": { "start": "2021-01-12T11:53:27.000Z" } }, "logId": { "keyId": "{{Convert.ToBase64String(LogId)}}" } } ],
          "certificateAuthorities": [ { "certChain": { "certificates": [ { "rawBytes": "{{Convert.ToBase64String(Root.RawData)}}" } ] }, "validFor": { "start": "2021-01-12T11:53:27.000Z" } } ]
        }
        """;

    /// <summary>Signs an entry timestamp as Rekor v1 does.</summary>
    public byte[] SignEntryTimestamp(byte[] body, string integratedTime, string logIndex)
    {
        var canonicalJson = $"{{\"body\":\"{Convert.ToBase64String(body)}\",\"integratedTime\":{integratedTime},\"logID\":\"{Convert.ToHexString(LogId).ToLowerInvariant()}\",\"logIndex\":{logIndex}}}";
        return logKey.SignData(Encoding.ASCII.GetBytes(canonicalJson), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }

    /// <summary>Gives the proof that an entry is the second of the log's two.</summary>
    public MerkleInclusionProof ProofOf(byte[] body)
    {
        var root = SHA256.HashData([1, .. FirstLeafHash, .. SHA256.HashData([0, .. body])]);
        return new(1, 2, root, [FirstLeafHash], Checkpoint(root));
    }

    /// <summary>Writes a checkpoint and signs it with the log's key.</summary>
    public string Checkpoint(byte[] root, string size = "2", string origin = LogName + " - 1234", string keyName = LogName)
    {
        var text = $"{origin}\n{size}\n{Convert.ToBase64String(root)}\nTimestamp: 1790856300\n";
        return $"{text}\n{NoteSignature(keyName, LogId[..4], logKey.SignData(Encoding.UTF8.GetBytes(text), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))}";
    }

    /// <summary>Writes a signed note's signature line.</summary>
    public static string NoteSignature(string keyName, byte[] keyId, byte[] signature) => $"\u2014 {keyName} {Convert.ToBase64String([.. keyId, .. signature])}\n";

    /// <summary>Writes the body Rekor v2 stores for a signature: a <c>hashedrekord</c> 0.0.2 entry.</summary>
    public static byte[] HashedRekordVersion2(X509Certificate2 certificate, byte[] artifact, byte[] signature) =>
        Encoding.ASCII.GetBytes($$$$$$"""{"apiVersion":"0.0.2","kind":"hashedrekord","spec":{"hashedRekordV002":{"data":{"algorithm":"SHA2_256","digest":"{{{{{{Convert.ToBase64String(SHA256.HashData(artifact))}}}}}}"},"signature":{"content":"{{{{{{Convert.ToBase64String(signature)}}}}}}","verifier":{"keyDetails":"PKIX_ECDSA_P256_SHA_256","x509Certificate":{"rawBytes":"{{{{{{Convert.ToBase64String(certificate.RawData)}}}}}}"} } } } } }""");

    /// <summary>Writes the body Rekor stores for a signature: a <c>hashedrekord</c> 0.0.1 entry.</summary>
    public static byte[] HashedRekord(X509Certificate2 certificate, byte[] artifact, byte[] signature) =>
        HashedRekord(certificate.ExportCertificatePem(), artifact, signature);

    /// <summary>Writes the body Rekor stores for a signature that verifies with a certificate or public key in PEM.</summary>
    public static byte[] HashedRekord(string verifierPem, byte[] artifact, byte[] signature)
    {
        var pem = Convert.ToBase64String(Encoding.ASCII.GetBytes(verifierPem + "\n"));
        return Encoding.ASCII.GetBytes($$$$$"""{"apiVersion":"0.0.1","kind":"hashedrekord","spec":{"data":{"hash":{"algorithm":"sha256","value":"{{{{{Convert.ToHexString(SHA256.HashData(artifact)).ToLowerInvariant()}}}}}"}},"signature":{"content":"{{{{{Convert.ToBase64String(signature)}}}}}","publicKey":{"content":"{{{{{pem}}}}}"}}}}""");
    }

    /// <summary>Writes the body Rekor v2 stores for a signature by a managed key.</summary>
    public static byte[] HashedRekordVersion2(byte[] publicKey, byte[] artifact, byte[] signature) =>
        Encoding.ASCII.GetBytes($$$$$$"""{"apiVersion":"0.0.2","kind":"hashedrekord","spec":{"hashedRekordV002":{"data":{"algorithm":"SHA2_256","digest":"{{{{{{Convert.ToBase64String(SHA256.HashData(artifact))}}}}}}"},"signature":{"content":"{{{{{{Convert.ToBase64String(signature)}}}}}}","verifier":{"keyDetails":"PKIX_ECDSA_P256_SHA_256","publicKey":{"rawBytes":"{{{{{{Convert.ToBase64String(publicKey)}}}}}}"} } } } } }""");

    public static string RootPem(params X509Certificate2[] certificates) =>
        string.Concat(certificates.Select(certificate => certificate.ExportCertificatePem() + "\n"));

    /// <summary>
    /// Issues a signing certificate for <paramref name="key" />. <paramref name="logging" /> gives the extension with the
    /// timestamps of certificate transparency logs, from the certificate as they take it in: without that extension.
    /// </summary>
    public X509Certificate2 Issue(AsymmetricAlgorithm key, Action<SubjectAlternativeNameBuilder>? names = null, string? issuerV2 = Issuer, string? issuerV1 = null, bool withSubjectAlternativeName = true, byte[]? undecodedIssuerV2 = null, Func<X509Certificate2, X509Extension>? logging = null)
    {
        var request = key is ECDsa ecdsa
            ? new CertificateRequest("", ecdsa, HashAlgorithmName.SHA256)
            : new CertificateRequest("", (RSA)key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.3")], false));
        if (withSubjectAlternativeName)
        {
            SubjectAlternativeNameBuilder builder = new();
            (names ?? (b => b.AddEmailAddress(Email)))(builder);
            request.CertificateExtensions.Add(builder.Build(true));
        }

        if (issuerV2 is not null)
        {
            AsnWriter writer = new(AsnEncodingRules.DER);
            writer.WriteCharacterString(UniversalTagNumber.UTF8String, issuerV2);
            request.CertificateExtensions.Add(new X509Extension("1.3.6.1.4.1.57264.1.8", writer.Encode(), false));
        }

        if (undecodedIssuerV2 is not null)
        {
            request.CertificateExtensions.Add(new X509Extension("1.3.6.1.4.1.57264.1.8", undecodedIssuerV2, false));
        }

        if (issuerV1 is not null)
        {
            request.CertificateExtensions.Add(new X509Extension("1.3.6.1.4.1.57264.1.1", Encoding.UTF8.GetBytes(issuerV1), false));
        }

        if (logging is not null)
        {
            using var unlogged = Create(request);
            request.CertificateExtensions.Add(logging(unlogged));
        }

        return Create(request);
    }

    /// <summary>Writes a v0.3 bundle (or an older one with an <c>x509CertificateChain</c>) as cosign does, its log entry signed by this log.</summary>
    public string Bundle(X509Certificate2 certificate, byte[] artifact, byte[] signature, string mediaVersion = "v0.3", string algorithm = "SHA2_256", string integratedTime = "\"1790856300\"")
    {
        var raw = Convert.ToBase64String(certificate.RawData);
        var material = mediaVersion == "v0.3"
            ? $"\"certificate\": {{ \"rawBytes\": \"{raw}\" }}"
            : $"\"x509CertificateChain\": {{ \"certificates\": [ {{ \"rawBytes\": \"{raw}\" }} ] }}";
        return Bundle(material, HashedRekord(certificate, artifact, signature), artifact, signature, mediaVersion, algorithm, integratedTime);
    }

    /// <summary>Writes a v0.3 bundle signed with a managed key, as cosign does: with a hint at the key, the SHA-256 of its DER.</summary>
    public string KeyBundle(byte[] publicKey, byte[] artifact, byte[] signature) =>
        Bundle($$"""
            "publicKey": { "hint": "{{Convert.ToBase64String(SHA256.HashData(publicKey))}}" }
            """, HashedRekord(PemEncoding.WriteString("PUBLIC KEY", publicKey), artifact, signature), artifact, signature, "v0.3", "SHA2_256", "\"1790856300\"");

    private string Bundle(string material, byte[] body, byte[] artifact, byte[] signature, string mediaVersion, string algorithm, string integratedTime)
    {
        var signedEntryTimestamp = SignEntryTimestamp(body, integratedTime.Trim('"'), "1");
        var proof = ProofOf(body);
        return $$"""
            {
              "mediaType": "application/vnd.dev.sigstore.bundle.{{mediaVersion}}+json",
              "verificationMaterial": {
                {{material}},
                "tlogEntries": [ {
                  "logIndex": "1", "logId": { "keyId": "{{Convert.ToBase64String(LogId)}}" }, "integratedTime": {{integratedTime}},
                  "inclusionPromise": { "signedEntryTimestamp": "{{Convert.ToBase64String(signedEntryTimestamp)}}" },
                  "inclusionProof": { "logIndex": "1", "rootHash": "{{Convert.ToBase64String(proof.RootHash)}}", "treeSize": "2", "hashes": [ "{{Convert.ToBase64String(FirstLeafHash)}}" ], "checkpoint": { "envelope": {{JsonSerializer.Serialize(proof.CheckpointEnvelope)}} } },
                  "canonicalizedBody": "{{Convert.ToBase64String(body)}}"
                } ]
              },
              "messageSignature": {
                "messageDigest": { "algorithm": "{{algorithm}}", "digest": "{{Convert.ToBase64String(SHA256.HashData(artifact))}}" },
                "signature": "{{Convert.ToBase64String(signature)}}"
              }
            }
            """;
    }

    private X509Certificate2 Create(CertificateRequest request) =>
        request.Create(Root.SubjectName, X509SignatureGenerator.CreateForECDsa(rootKey), IssuedAt, IssuedAt.AddMinutes(10), [1, 2, 3, 4]);

    public static byte[] Sign(ECDsa key, byte[] artifact) =>
        key.SignData(artifact, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

    public void Dispose()
    {
        Root.Dispose();
        rootKey.Dispose();
        logKey.Dispose();
    }
}
