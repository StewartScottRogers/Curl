# ADR-1758 — `--sigstore-bundle` requires proof that a trusted log holds the signature

- **Status:** Accepted (changes ADR-1696; changed by ADR-1770)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7081.

## Context

ADR-1696 left the inclusion proof and checkpoint of a bundle's transparency log entries unchecked, so five deliberately
broken bundles of the sigstore-conformance suite were accepted. A log is worth something only when a signature that is
not in it is refused: otherwise a stolen identity can sign without leaving a trace.

## Decision

- **Every log entry in the bundle must verify**, or the transfer fails with exit 60:
  - Its body names the bundle's digest, signature and certificate. `hashedrekord` 0.0.1 and 0.0.2 and `rekord` 0.0.1
    are read.
  - A signed entry timestamp it carries is by a trusted log, even when an RFC 3161 timestamp already dates the signature.
  - Its Merkle inclusion proof (RFC 9162 section 2.1.3.2, SHA-256) leads from the body to the stated root hash.
  - Its checkpoint is a C2SP signed note with exactly one signature by the log the entry names. Key name and key ID must
    both match, and the key must have been in use at every authenticated signing time. Lines by other keys, such as
    witnesses, are ignored.
  - The checkpoint's origin is the log's name, alone or followed by ` - ` and a Rekor v1 tree ID, and its tree size and
    root hash are the proof's.
- **The proof's own tree size and root hash must equal the checkpoint's.** Rekor v2's client guide lets a client ignore
  those copies; the protobuf calls them required, and a bundle that contradicts itself is refused.
- **A v0.1 bundle needs a signed entry timestamp instead of a proof**, as `sigstore_bundle.proto` specifies: v0.1 predates
  required proofs. A proof it does carry must still lead to its root hash, and a checkpoint it carries must verify.
- **A bundle without a log entry is refused, unless the trusted root lists no log.** Otherwise removing a bad entry would
  be a way round the checks. A Sigstore instance that runs no log says so in its `trusted_root.json`.
- **Only bundle versions 0.1 to 0.3 are read.** Which rules hold depends on the version, so an unknown one is an
  unreadable bundle, exit 26.
- **The log's name is its `baseUrl` without the scheme.** A trusted root without a `baseUrl` verifies no checkpoint of
  that log.
- **Log keys** may be ECDSA P-256, P-384 or P-521, with the hash that goes with the curve, or Ed25519. An RSA or ML-DSA key
  verifies nothing, so its log's bundles are refused.

## Still left out

- Whether witnesses cosigned the checkpoint: the trusted root names none.
- The certificate transparency timestamp embedded in the signing certificate; ADR-1770 verifies it.
