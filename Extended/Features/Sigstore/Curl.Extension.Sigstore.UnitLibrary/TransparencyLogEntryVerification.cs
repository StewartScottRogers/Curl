namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies that a trusted log holds a bundle's signature (Sigstore client specification, "Transparency Log Entry"): each
/// entry is for that signature, a signed entry timestamp it carries is the log's, and its inclusion proof leads to the root
/// hash of a checkpoint the log signed. A v0.1 bundle, made before proofs were required, needs only the timestamp.
/// </summary>
internal static class TransparencyLogEntryVerification
{
    private const string NoProof = "it has no inclusion proof with a checkpoint";

    /// <summary>Verifies every transparency log entry of a bundle.</summary>
    /// <param name="bundle">The bundle.</param>
    /// <param name="verifier">The DER signing certificate, or the DER managed key, each entry must name.</param>
    /// <param name="logs">The trusted logs. When there are none, a bundle without entries passes: the trusted root's owner runs no log.</param>
    /// <param name="signingTimes">The bundle's authenticated signing times, when a log's key must have been in use.</param>
    /// <returns>Why the bundle fails, or <see langword="null" /> when every entry verifies.</returns>
    public static string? FailureOf(SigstoreBundle bundle, byte[] verifier, IReadOnlyList<TransparencyLogKey> logs, IReadOnlyList<DateTimeOffset> signingTimes)
    {
        if (bundle.LogEntries.Count == 0)
        {
            return logs.Count == 0 ? null : "the bundle has no transparency log entry";
        }

        var reason = bundle.LogEntries.Select(entry => ReasonAgainst(entry, bundle, verifier, logs, signingTimes)).FirstOrDefault(found => found is not null);
        return reason is null ? null : $"the bundle's transparency log entry does not verify: {reason}";
    }

    private static string? ReasonAgainst(TransparencyLogEntry entry, SigstoreBundle bundle, byte[] verifier, IReadOnlyList<TransparencyLogKey> logs, IReadOnlyList<DateTimeOffset> signingTimes)
    {
        if (!LoggedSignature.IsFor(entry.CanonicalizedBody, bundle, verifier))
        {
            return "it is not for the bundle's signature";
        }

        if ((entry.SignedTimestamp.Length > 0 || !bundle.NeedsInclusionProof) && !SignedEntryTimestamp.IsByOneOf(logs, entry))
        {
            return "its signed entry timestamp is not by a trusted log";
        }

        return ReasonAgainstInclusion(entry, bundle.NeedsInclusionProof, [.. logs.Where(log => log.LogId.AsSpan().SequenceEqual(entry.LogId) && signingTimes.All(log.ValidFor.Contains))]);
    }

    private static string? ReasonAgainstInclusion(TransparencyLogEntry entry, bool needsProof, IReadOnlyList<TransparencyLogKey> logs)
    {
        if (entry.InclusionProof is not { } proof)
        {
            return needsProof ? NoProof : null;
        }

        if (!proof.LeadsToRootFrom(entry.CanonicalizedBody))
        {
            return "its inclusion proof does not lead to its root hash";
        }

        // Clients wrote proofs without a checkpoint into v0.1 bundles; such a proof adds nothing to the log's promise.
        return proof.CheckpointEnvelope.Length == 0
            ? needsProof ? NoProof : null
            : ReasonAgainstCheckpoint(proof, logs);
    }

    private static string? ReasonAgainstCheckpoint(MerkleInclusionProof proof, IReadOnlyList<TransparencyLogKey> logs)
    {
        if (SignedNote.Parse(proof.CheckpointEnvelope) is not { } note || logs.FirstOrDefault(note.IsSignedBy) is not { } log)
        {
            return "its checkpoint is not signed by the log";
        }

        return TransparencyLogCheckpoint.Parse(note.Text) is { } checkpoint && checkpoint.IsOf(log) && StatesTreeOf(proof, checkpoint)
            ? null
            : "its checkpoint does not state the log's name and the inclusion proof's tree";
    }

    private static bool StatesTreeOf(MerkleInclusionProof proof, TransparencyLogCheckpoint checkpoint) =>
        checkpoint.TreeSize == proof.TreeSize && checkpoint.RootHash.AsSpan().SequenceEqual(proof.RootHash);
}
