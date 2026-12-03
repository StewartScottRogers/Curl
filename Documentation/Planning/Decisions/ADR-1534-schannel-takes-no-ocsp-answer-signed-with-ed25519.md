# ADR-1534: The Schannel revocation check takes no OCSP answer signed with Ed25519

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6212).

## Context

Fitness finding STD-252: an intermediate `intOC3` (RSA) issues a delegated OCSP responder with
an Ed25519 key, `id-kp-OCSPSigning` and `id-pkix-ocsp-nocheck`, which signs good and revoked
answers for leaves under `intOC3`. With `--cacert intOC3.pem`, real curl 8.22.0 Schannel on
Windows exits 60 `schannel: the revocation status is unknown` for the good leaf (directly and
through an HTTPS proxy), and the revoked leaf passes under `--ssl-revoke-best-effort`:
CryptoAPI cannot verify an Ed25519 signature, so it has no answer. Responders with P-256, P-521
and brainpoolP256 keys pass in both builds. Curl verified the Ed25519 signature (RFC 8410), so
it used the answer: the good leaf passed and the revoked one failed even with best-effort.
curl's OpenSSL build verifies Ed25519, so `--cert-status` must keep doing so.

## Decision

- `OcspStapleVerifier.VerifyForSchannelRevocationCheck` treats an Ed25519 signature, over the
  response or over a delegated responder's certificate, as one that does not verify
  (`SignatureInvalid`), beside the RSASSA-PSS mask-hash rule of ADR-1501.
  `ServerCertificateVerification` already reports any status but good or revoked as no answer,
  which is curl's "unknown".
- `OcspStapleVerifier.Verify` (`--cert-status`, OpenSSL's rules) and
  `OcspSignatureAlgorithm.FindRule` are unchanged, for the reasons ADR-1501 gives.

## Consequences

The rule holds on every platform for the Schannel entry point, which only the Windows build
calls. ECDSA responders (the P-521 control) still pass.
