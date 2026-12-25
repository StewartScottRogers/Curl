# ADR-1772 — `--sigstore-key` names the managed key that must have signed a bundle

- **Status:** Accepted (changes ADR-1101, ADR-1759); ADR-1924 adds RSA-PSS and Ed25519ph signatures
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7122.

## Context

A bundle signed with a key its owner manages holds `verificationMaterial.publicKey`, a hint, in place of a Fulcio
certificate. The bundle format (protobuf-specs `PublicKeyIdentifier`) calls the hint unauthenticated and leaves its form to
signer and verifier to agree on out of band. `cosign verify-blob --key` and sigstore-conformance's `--key` take the key from
the user. `--sigstore-bundle` refused such a bundle as unreadable.

## Decision

- **`--sigstore-key <pem-file>`** names the trusted public key, a PEM `PUBLIC KEY` block. It takes the place of
  `--sigstore-identity`, `--sigstore-issuer` and `--sigstore-root`, which judge a certificate; with any of them it is refused
  with exit 2. `--sigstore-trusted-root` still gives the logs and timestamp authorities, by default the public ones.
- **Only the user's key is ever used.** A bundle with a key hint and no `--sigstore-key` fails with exit 60, and so does a
  bundle with a certificate when `--sigstore-key` is given. The hint is not compared: it is unauthenticated, and its form is
  the signer's own.
- **All else stays:** the digest or in-toto subject, the signature, an authenticated signing time, every RFC 3161
  timestamp (ADR-1771) and every transparency log entry with its inclusion proof. The entry must name the user's key.
- **Keys:** ECDSA P-256, P-384 and P-521 with their curve's hash, Ed25519 over the signed bytes, and RSA from 2048 bits
  with PKCS #1 v1.5 and SHA-256. Another key, or a file without one, fails with exit 26.
- A bundle holds exactly one of a certificate, a certificate chain and a key hint, as the format's `oneof` says; one with two
  is unreadable (exit 26).

## Added later

- RSA-PSS and Ed25519ph signatures, which the algorithm registry also lists (BL-7134, ADR-1924).
