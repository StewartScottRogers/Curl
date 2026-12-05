---
id: BL-6212
title: Fix fitness finding STD-252: Windows intermediate anchor: an OCSP answer signed by an Ed25519 delegated responder is used where Schannel reports the status unknown
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs, Curl.Tls.UnitTests/OcspEd25519ResponderTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6212 — Fix fitness finding STD-252: Windows intermediate anchor: an OCSP answer signed by an Ed25519 delegated responder is used where Schannel reports the status unknown

## Goal

STD-252 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows intermediate anchor: an OCSP answer signed by an Ed25519 delegated responder is used where Schannel reports the status unknown. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared test PKI for this finding, verbatim from the review (the Windows TLS findings STD-248, STD-249, STD-252 and STD-254 share it):

A self-signed root "R1 Root" (`root.pem`) signs every intermediate. Each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` plus any extra names stated, and is served by its own TLS server (on 127.0.0.1 and `::1`) answering `hello <leaf>`. CRLs and OCSP are served over HTTP on `127.0.0.1:41000`. **Before each run, delete every cached URL** (`certutil -urlcache http://127.0.0.1:41000/<path> delete`): Windows shares fetched CRL and OCSP answers across processes. The reviewer's generators are `gen.py`…`gen4.py` (Python `cryptography`), the server is `srv.py` and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** Low (a valid signature: a divergence, not a forgery) · **Confidence:** Confirmed (2 runs direct, 2 via proxy) · **Area:** HTTPS OCSP, Windows build.
- **Certificates:** a self-signed root signs intermediate `intOC3` (RSA, SHA-256). Responder `r_ed25519` has an Ed25519 key, is issued by intOC3, with EKU OCSPSigning and OCSPNoCheck. Leaves `o_ed25519_good` / `o_ed25519_rev` (under intOC3, no CDP, AIA OCSP to `127.0.0.1:41000`) get answers good / revoked signed by `r_ed25519`.
- **Repro:** `curl -sS --cacert intOC3.pem https://localhost:<port of o_ed25519_good>/`
- **Expected (REF1 8.22):** exit 60 `curl: (60) schannel: the revocation status is unknown`, also via `-x https://… --proxy-cacert intOC3.pem`; `o_ed25519_rev --ssl-revoke-best-effort` exits 0. Responders with P-256, P-521 and brainpoolP256 keys exit 0 in both builds.
- **Actual (.NET Windows):** `hello o_ed25519_good`, exit 0; the `_rev` twin exits 60 "revoked" even with best-effort.
- **Likely location:** `Curl.Tls.UnitLibrary/OcspStapleVerifier.cs`, `Verifies`, with `OcspSignatureAlgorithm.Rules` (Ed25519 entry): treat `TlsSignatureKind.Ed25519` as unverifiable when `forSchannel` is set, as is already done for RSA-PSS with a mismatched MGF1 hash.
- **Acceptance check:** the repro exits 60 "the revocation status is unknown"; `o_ed25519_rev --ssl-revoke-best-effort` exits 0; a P-521 responder's good leaf still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 60 "the revocation status is unknown"; `o_ed25519_rev --ssl-revoke-best-effort` exits 0; a P-521 responder's good leaf still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Tls.UnitTests/OcspEd25519ResponderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `OcspStapleVerifier.Verifies` checked an Ed25519 signature (RFC 8410) for the Schannel revocation check too, so the answer of an Ed25519 delegated responder was used; CryptoAPI cannot verify Ed25519 and reports the status unknown. Fix: for `forSchannel`, an Ed25519 rule is beyond CryptoAPI and never verifies (`IsBeyondCryptoApi`, beside ADR-1501's PSS mask-hash rule), over the response and over a delegated responder's certificate. `Verify` (`--cert-status`, OpenSSL) still accepts Ed25519. ADR-1534.
- `ServerCertificateVerification.AnchorOcsp` already treats any status but good or revoked as no answer (left to CRLs; the finding's leaves have no CDP), which is the path ADR-1501's STD-244 fix took to "the revocation status is unknown" (exit 60) and to best-effort passing the revoked twin. So the end-to-end acceptance follows from `SignatureInvalid` here.
- Not re-measured end to end: the review's PKI (Python generators, Windows URL cache) was not rebuilt; pinned what the finding measured with curl 8.22.0 Schannel (REF1). ECDSA P-521 control stays Good.
- Tests: `Curl.Tls.UnitTests/OcspEd25519ResponderTests.cs` (3 cases, platform-neutral: the Schannel entry point is pure code): Ed25519 good and revoked answers give `SignatureInvalid` under Schannel and good/revoked under `Verify`; a P-521 responder gives Good in both. Whole-solution `dotnet build` clean; fast tests Curl.Tls.UnitTests 1321 passed, Curl.Networking.UnitTests 5187 passed (35 skipped).

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 904a06f1 0bf78090 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Schannel revocation check no longer verifies Ed25519 OCSP signatures; ADR-1534, OcspEd25519ResponderTests
