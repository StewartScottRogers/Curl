namespace Curl.Extension.Sigstore;

/// <summary>
/// The parts of a bundle's transparency log entry (protobuf-specs <c>TransparencyLogEntry</c>) it is verified with. Nothing
/// here is authenticated until <see cref="TransparencyLogEntryVerification" /> has verified it.
/// </summary>
/// <param name="LogId">The <c>logId.keyId</c> bytes; empty when absent.</param>
/// <param name="LogIndex">The <c>logIndex</c>; 0 when absent, as proto3 JSON leaves a zero out.</param>
/// <param name="IntegratedTime">The <c>integratedTime</c>: when the log says it took the entry in.</param>
/// <param name="CanonicalizedBody">The <c>canonicalizedBody</c>: the entry as the log stored it, naming the digest, signature and certificate; empty when absent.</param>
/// <param name="SignedTimestamp">The <c>inclusionPromise.signedEntryTimestamp</c>: the log's signature; empty when absent, as in a Rekor v2 entry.</param>
/// <param name="InclusionProof">The <c>inclusionProof</c>, or <see langword="null" /> when absent.</param>
internal sealed record TransparencyLogEntry(byte[] LogId, long LogIndex, DateTimeOffset IntegratedTime, byte[] CanonicalizedBody, byte[] SignedTimestamp, MerkleInclusionProof? InclusionProof);
