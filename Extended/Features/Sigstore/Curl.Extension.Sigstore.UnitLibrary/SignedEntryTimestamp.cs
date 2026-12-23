using System.Globalization;
using System.Text;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies a Rekor v1 signed entry timestamp, the log's promise to include an entry (Sigstore client specification,
/// "Transparency Log Entry"): a signature by the log's key over the RFC 8785 canonical JSON of the entry's
/// <c>body</c>, <c>integratedTime</c>, <c>logID</c> and <c>logIndex</c>. It is what authenticates an
/// <c>integratedTime</c>; an inclusion proof and its checkpoint do not cover that time.
/// </summary>
internal static class SignedEntryTimestamp
{
    /// <summary>Gives the time a trusted log logged the bundle's signature.</summary>
    /// <param name="entry">One of the bundle's transparency log entries.</param>
    /// <param name="bundle">The bundle, whose digest and signature the entry must be for.</param>
    /// <param name="verifier">The DER signing certificate, or the DER managed key, the entry must name.</param>
    /// <param name="logs">The trusted logs.</param>
    /// <returns>The entry's integrated time, or <see langword="null" /> when no trusted log signed it for this bundle.</returns>
    public static DateTimeOffset? AuthenticatedTimeOf(TransparencyLogEntry entry, SigstoreBundle bundle, byte[] verifier, IReadOnlyList<TransparencyLogKey> logs) =>
        IsByOneOf(logs, entry) && LoggedSignature.IsFor(entry.CanonicalizedBody, bundle, verifier) ? entry.IntegratedTime : null;

    /// <summary>Tells whether a trusted log signed an entry's timestamp.</summary>
    /// <param name="logs">The trusted logs.</param>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true" /> when the log the entry names did, with a key in use at the entry's integrated time.</returns>
    public static bool IsByOneOf(IReadOnlyList<TransparencyLogKey> logs, TransparencyLogEntry entry) =>
        logs.Any(log => log.LogId.AsSpan().SequenceEqual(entry.LogId) && log.ValidFor.Contains(entry.IntegratedTime) && log.Verifies(SignedBytesOf(entry), entry.SignedTimestamp));

    /// <summary>Gives the bytes a log signs for an entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The canonical JSON. Base64, hexadecimal and integers need no JSON escape.</returns>
    internal static byte[] SignedBytesOf(TransparencyLogEntry entry) =>
        Encoding.UTF8.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"body\":\"{Convert.ToBase64String(entry.CanonicalizedBody)}\",\"integratedTime\":{entry.IntegratedTime.ToUnixTimeSeconds()},\"logID\":\"{Convert.ToHexStringLower(entry.LogId)}\",\"logIndex\":{entry.LogIndex}}}"));
}
