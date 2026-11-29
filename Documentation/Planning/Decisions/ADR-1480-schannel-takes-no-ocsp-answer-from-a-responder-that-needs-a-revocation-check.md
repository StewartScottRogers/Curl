# ADR-1480: The Schannel revocation checks take no OCSP answer from a delegated responder that needs its own revocation check

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6106)

## Context

Fitness finding STD-234: a delegated OCSP responder without `id-pkix-ocsp-nocheck` was trusted
without any check of its own revocation. The fitness review of 2026-11-28 13:01 measured curl
8.22.0 Schannel below a non-self-signed `--cacert` anchor, with a "good" signed by such a
responder for a leaf that has no CRL distribution point:

| Responder | curl 8.22.0 Schannel |
| --- | --- |
| no nocheck, CRL distribution point, listed on that CRL | exit 60, revocation status unknown |
| no nocheck, CRL distribution point, not listed | exit 60, revocation status unknown |
| no nocheck, no CRL distribution point | exit 0 |
| nocheck | exit 0 |

A "revoked" answer from the first two exits 0 with `--ssl-revoke-best-effort`.

Measured again on 2026-11-28 against a loopback mock below an intermediate `--cacert`, with
Git for Windows curl 8.21.0 Schannel: the same exit codes for all four rows and for the
"revoked" answer with `--ssl-revoke-best-effort`, and Curl then gave the same.

## Decision

`OcspStapleVerifier.VerifyForSchannelRevocationCheck` reports `ResponderNotAuthorised` for a
delegated responder that carries the CRL distribution points extension and lacks
`id-pkix-ocsp-nocheck`. The responder's CRL is not fetched: Schannel refuses a clean responder
as it does a revoked one. The answer then counts for nothing, so the CRL of the certificate
asked about decides, and without one the status is unknown.

`Verify`, which `--cert-status` uses and which follows curl's OpenSSL build, is unchanged.

## Consequences

- The same rule holds for a stapled response on the Windows build: such a staple neither
  answers for the server's certificate nor revokes it.
- A responder that publishes its revocation only some other way (its own OCSP address, with no
  distribution point) is still accepted; that case was not measured.
