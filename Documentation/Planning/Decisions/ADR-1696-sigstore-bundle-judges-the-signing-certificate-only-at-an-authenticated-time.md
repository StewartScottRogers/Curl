# ADR-1696 — `--sigstore-bundle` judges the signing certificate only at an authenticated time

- **Status:** Accepted (changes ADR-1101)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6993.

## Context

Fitness finding EXT-239: ADR-1101 checked the ten-minute Fulcio certificate at the bundle's `integratedTime` without
checking who wrote that time. Whoever holds an old, leaked signing key could write any time and sign for ever.

Two things in a bundle say when it was signed and are signed themselves. A Rekor v1 *signed entry timestamp*
(`inclusionPromise`) is the log's signature over the entry's body, `integratedTime`, `logID` and `logIndex`. An RFC 3161
timestamp is a timestamp authority's signature over a time and the hash of the bundle's signature. An inclusion proof
and its checkpoint show only that an entry is in the log: they do not cover `integratedTime`.

## Decision

- **Only an authenticated time counts.** It is the `integratedTime` of an entry whose signed entry timestamp verifies
  with a trusted log's key and whose body names this bundle's digest, signature and certificate, or the time of an RFC
  3161 timestamp over the bundle's signature by a trusted authority. The log's key or the authority must have been in
  use then (`validFor`, both ends included). Every authenticated time in the bundle must be in the certificate's
  lifetime. A bundle with none fails with exit 60 and says it does not prove when it was signed.
- **`--sigstore-trusted-root <json-file>`** gives the trust as Sigstore's own `trusted_root.json`: Fulcio authorities,
  logs and timestamp authorities. With `--sigstore-root` too, the Fulcio authorities are those of the PEM file. An
  unreadable or malformed file, one with a `validFor` that has no `start` included, fails with exit 26.
- **The public Rekor v1 key is built in**, and used only without `--sigstore-trusted-root`, so a command line with
  `--sigstore-root` alone still verifies the bundles Sigstore's public instance made. ADR-1101 embeds no Fulcio root,
  because it would go stale; that stands. This log has had one key since 2021; were it replaced, new bundles would be
  refused, and were it stolen, a trusted root file is the way to stop trusting it. No timestamp authority is built in:
  a Rekor v2 bundle, which has no signed time but its RFC 3161 one, needs `--sigstore-trusted-root`.
- **RFC 3161 and its CMS are read by hand** with `System.Formats.Asn1`: `System.Security.Cryptography.Pkcs` is a
  package. ECDSA and RSA PKCS #1 v1.5 signatures with SHA-256, SHA-384 or SHA-512 are supported.

## Still left out

- **Log inclusion.** The inclusion proof and checkpoint are not verified, and the help says so: a bundle proves when it was signed, not that the log can be audited for it. sigstore-conformance's cases that break only those are accepted.
- Signatures over a digest other than SHA-256, such as those of an ECDSA P-384 key (ADR-1101).
