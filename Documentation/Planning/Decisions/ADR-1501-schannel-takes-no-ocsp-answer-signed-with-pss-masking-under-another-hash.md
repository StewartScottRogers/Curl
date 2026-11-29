# ADR-1501: The Schannel revocation check takes no OCSP answer signed with RSASSA-PSS masking under another hash

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6117).

## Context

Fitness finding STD-244: an OCSP answer signed by the issuing CA with RSASSA-PSS whose MGF1
hash differs from its signature hash (SHA-384 with MGF1-SHA256, SHA-256 with MGF1-SHA512,
SHA-256 with explicit MGF1-SHA1) is, for real curl 8.22.0 Schannel on Windows, unverifiable:
CryptoAPI reports the revocation status unknown, so the transfer exits 60
`schannel: the revocation status is unknown`, and the "revoked" twins of those answers pass
under `--ssl-revoke-best-effort`. Answers whose MGF1 hash is the signature hash pass. Curl
verified every stated MGF1 hash (ADR-1432), so it used the answer. curl's OpenSSL build takes
the stated MGF1 hash whatever the signature hash is, so `--cert-status` must keep doing so.

## Decision

- `OcspStapleVerifier.VerifyForSchannelRevocationCheck` treats an RSASSA-PSS signature, over
  the response or over a delegated responder's certificate, whose MGF1 hash is not its hash
  as one that does not verify (`SignatureInvalid`). `ServerCertificateVerification` already
  reports any status but good or revoked as no answer, which is curl's "unknown".
- `OcspStapleVerifier.Verify` (`--cert-status`, OpenSSL's rules) is unchanged, and
  `OcspSignatureAlgorithm.FindRule` still returns the stated rule: it cannot tell which build
  asks, and reading the OS inside it would hide the rule from its tests.

## Consequences

The rule holds on every platform for the Schannel entry point, which only the Windows build
calls. Matched-hash PSS answers (the `z_p384` and `z_p512` controls) still pass.
