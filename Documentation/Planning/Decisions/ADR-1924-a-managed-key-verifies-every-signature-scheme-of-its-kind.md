# ADR-1924: A managed key verifies every signature scheme of its kind

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7134)
- Amends: [ADR-1772](ADR-1772-sigstore-key-names-the-managed-key-that-must-have-signed-a-bundle.md) (its list of keys)

## Context

Sigstore's algorithm registry (protobuf-specs `sigstore_common.proto`) lists two schemes each for RSA keys (PKCS #1 v1.5 and PSS, both SHA-256)
and Ed25519 keys (Ed25519 and Ed25519ph). `--sigstore-key` took only the first of each. A PEM public key does not name the scheme. A bundle, or
its log entry, may, but the bundle is what is being judged.

Sigstore's Go code signs PSS with the longest salt the key admits and verifies any salt length (read in sigstore/sigstore, `rsapss.go`).

## Decision

- `ManagedKey` accepts a signature that verifies under either scheme of the key's kind. No option chooses, and nothing in the bundle is asked.
- RSA-PSS is SHA-256, MGF1 with SHA-256 and any salt length. Ed25519ph has no context.
- Only the user's key gains the schemes. Certificates and transparency logs keep theirs.

## Consequences

- To pass, a signature must still have been made with the private key the user trusts, over the same bytes. Ed25519ph signs under a prefix of its
  own (RFC 8032, dom2), and PSS and PKCS #1 v1.5 encodings differ, so a signature of one scheme does not verify as the other.
- `RsaPssVerification.Verify` takes no salt length to mean any. TLS and revocation lists still give the exact one.

## Alternatives considered

- **An option that names the scheme.** One more thing to get wrong, for no gain: the same private key signs either way. Rejected.
- **The bundle's `keyDetails`.** Present only in Rekor v2 entries, and written by the signer. Rejected.
