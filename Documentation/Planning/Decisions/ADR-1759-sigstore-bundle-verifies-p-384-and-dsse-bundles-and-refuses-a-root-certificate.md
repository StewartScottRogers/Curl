# ADR-1759 — `--sigstore-bundle` verifies P-384 and DSSE bundles, and refuses one with a root certificate

- **Status:** Accepted (changes ADR-1101 and ADR-1696)
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7082.

## Context

ADR-1101 read only bundles with a `messageSignature` made with an ECDSA P-256 key and SHA-256. The Sigstore client
specification also has bundles whose content is a DSSE envelope with an in-toto statement, the algorithm registry pairs
other curves with other hashes, and the bundle format forbids root certificates. sigstore-conformance tests all three.

## Decision

- **The key's curve chooses the hash:** SHA-256 for P-256, SHA-384 for P-384 and SHA-512 for P-521, as the algorithm
  registry pairs them. No other pairing verifies. The bundle's `messageDigest` may be SHA-256, SHA-384 or SHA-512 and must be
  the download's.
- **A DSSE envelope verifies the download it names.** Its `payloadType` must be `application/vnd.in-toto+json`, its
  payload an in-toto statement of version 1 or 0.1, and one subject of that statement must have the download's SHA-256,
  SHA-384 or SHA-512 digest. One matching digest is enough, as in-toto's digest sets match. The signature must verify over
  DSSE's pre-authentication encoding.
- **The statement's predicate is not judged,** and the help says so. The signer named the download in a statement; what
  the statement claims of it is for a policy tool. A signer who also signs statements that condemn files needs another
  check.
- **Log entries of an envelope** may be Rekor v1 `dsse` 0.0.1 and `intoto` 0.0.2, which hold the payload's digest, or
  `hashedrekord`, which holds the digest of the pre-authentication encoding. Each must also hold the bundle's signature and
  certificate, and a `dsse` or `intoto` entry exactly one signature.
- **An envelope without exactly one signature, or a bundle with both contents or neither, is unreadable:** exit 26.
- **A bundle that carries a root certificate is refused** with exit 60: any certificate in it whose subject is its issuer.
  `sigstore_bundle.proto` lets a verifier ignore one instead; sigstore-conformance wants it refused, and no conforming
  signer writes it. Other certificates beside the signing one are ignored, and never help to build its chain.

## Still left out

- Bundles signed with a managed key, which hold a key hint in place of a certificate (BL-7122; added by ADR-1772).
- RSA and Ed25519 signing certificates.
