using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// A bundle's <c>dsseEnvelope</c> (Dead Simple Signing Envelope) holding an in-toto statement: a signature over the
/// envelope's pre-authentication encoding, whose statement names the artifact among its subjects. What the statement
/// says about the artifact, its predicate, is not judged.
/// </summary>
/// <param name="PayloadType">The <c>payloadType</c>.</param>
/// <param name="Payload">The <c>payload</c> bytes: the statement's JSON.</param>
/// <param name="Signature">The bytes of the envelope's only signature.</param>
internal sealed record DsseEnvelope(string PayloadType, byte[] Payload, byte[] Signature) : SignedContent(Signature)
{
    private const string InTotoPayloadType = "application/vnd.in-toto+json";
    private const string NoStatement = "the bundle's DSSE envelope does not hold an in-toto statement";

    // The statement's two versions in use; their subjects are alike.
    private static readonly string[] StatementTypes = ["https://in-toto.io/Statement/v1", "https://in-toto.io/Statement/v0.1"];

    /// <inheritdoc />
    public override string? MismatchWith(ReadOnlySpan<byte> artifact)
    {
        if (PayloadType != InTotoPayloadType)
        {
            return NoStatement;
        }

        try
        {
            using var statement = JsonDocument.Parse(Payload);
            return StatementTypes.Contains(statement.RootElement.GetProperty("_type").GetString())
                ? SubjectMismatchWith(artifact, statement.RootElement.GetProperty("subject"))
                : NoStatement;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return NoStatement;
        }
    }

    /// <inheritdoc />
    public override ReadOnlySpan<byte> SignedBytesFor(ReadOnlySpan<byte> artifact) => PreAuthenticationEncoding();

    /// <inheritdoc />
    public override bool HasSignedBytesDigest(string? algorithm, byte[] digest) => NamedSha2Digest.IsOf(algorithm, digest, PreAuthenticationEncoding());

    /// <inheritdoc />
    public override bool HasPayloadDigest(string? algorithm, byte[] digest) => NamedSha2Digest.IsOf(algorithm, digest, Payload);

    private static string? SubjectMismatchWith(ReadOnlySpan<byte> artifact, JsonElement subjects)
    {
        foreach (var subject in subjects.EnumerateArray())
        {
            foreach (var digest in subject.GetProperty("digest").EnumerateObject())
            {
                if (IsDigestOf(artifact, digest))
                {
                    return null;
                }
            }
        }

        return "the bundle's in-toto statement does not name the download's SHA-2 digest";
    }

    // A digest set may also hold digests of other kinds, such as a git commit's, whose values need not be hexadecimal.
    private static bool IsDigestOf(ReadOnlySpan<byte> artifact, JsonProperty digest) =>
        NamedSha2Digest.HashNamed(digest.Name) is not null
        && NamedSha2Digest.IsOf(digest.Name, Convert.FromHexString(digest.Value.GetString() ?? string.Empty), artifact);

    // DSSE protocol, "Signature Definition": "DSSEv1" SP LEN(type) SP type SP LEN(payload) SP payload, lengths in bytes.
    private byte[] PreAuthenticationEncoding() =>
        [.. Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"DSSEv1 {Encoding.UTF8.GetByteCount(PayloadType)} {PayloadType} {Payload.Length} ")), .. Payload];
}
