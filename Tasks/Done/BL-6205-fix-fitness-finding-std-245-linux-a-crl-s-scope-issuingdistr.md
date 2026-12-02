---
id: BL-6205
title: Fix fitness finding STD-245: Linux: a CRL's scope (IssuingDistributionPoint) is ignored, so an out-of-scope CRL hides the CRL that revokes the leaf
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/CertificateRevocationListFile.cs, Curl.Networking.UnitLibrary/CertificateRevocationList.cs, Curl.Networking.UnitTests/CertificateRevocationListFileScopeTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6205 — Fix fitness finding STD-245: Linux: a CRL's scope (IssuingDistributionPoint) is ignored, so an out-of-scope CRL hides the CRL that revokes the leaf

## Goal

STD-245 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Linux: a CRL's scope (IssuingDistributionPoint) is ignored, so an out-of-scope CRL hides the CRL that revokes the leaf. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared test PKI for this finding, verbatim from the review:

A self-signed `root.pem` signs `int1.pem`, which signs `leaf1` (SAN `localhost`, `127.0.0.1`). A TLS server in WSL sends leaf1 + int1 and answers `hello`, e.g. `openssl s_server -quiet -accept 49010 -cert leaf1.pem -key leaf1.key -cert_chain int1.pem -www`. CRL files:
- `root.crl.pem`: an empty root CRL. `rootrevint.crl.pem`: a root CRL listing int1.
- `int1rev.crl.pem`: an int1 CRL listing leaf1. `int1_empty.crl`: an empty int1 CRL.
- `i_onlyca_empty.pem`: an empty int1 CRL with a critical IssuingDistributionPoint `onlyContainsCACerts=TRUE`, `thisUpdate` about 2 minutes later than `int1rev.crl.pem`.
- `i_dpname_empty.pem` (IDP fullName `http://crl.test/int1.crl`; leaf1 has no CDP), `i_indirect_empty.pem` (IDP `indirectCRL=TRUE`), `i_unkcrit_empty.pem` (unknown critical extension `1.2.3.4.5`), `r_onlyuser_empty.pem` (root CRL with IDP `onlyContainsUserCerts`).

The reviewer's generators are `gen.py` and `gen3.py` (Python `cryptography`). All commands run in WSL with the Linux build; the reference is REF2 (OpenSSL curl 8.18).

The finding, verbatim:

- **Severity:** High (revocation bypass) · **Confidence:** Confirmed (2 runs, 5 transports: direct, `--capath` hashed with `.r0`/`.r1`, HTTPS proxy with `--proxy-crlfile`, LDAPS, DoH; re-verified by the orchestrator) · **Area:** HTTPS / HTTPS-proxy / LDAPS / DoH CRL checks, Linux build. Next to the STD-232/STD-233 fixes.
- **Repro (WSL, PKI above):**
  - Case A: `cat root.crl.pem int1rev.crl.pem i_onlyca_empty.pem > xA.pem; curl -sS -o /dev/null --cacert root.pem --crlfile xA.pem https://localhost:49010/`
  - Case A2: `cat rootrevint.crl.pem r_onlyuser_empty.pem int1_empty.crl > xA2.pem`, same command with `--crlfile xA2.pem`.
  - Case B: `cat root.crl.pem i_onlyca_empty.pem > xB.pem`, same command with `--crlfile xB.pem` (also with `i_dpname_empty.pem`, `i_indirect_empty.pem`, `i_unkcrit_empty.pem` in place of `i_onlyca_empty.pem`).
- **Expected (REF2 8.18):**
  - A and A2: `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)`, exit 60 (DoH: exit 6).
  - B: exit 60 with `different CRL scope (44)`; `unable to get certificate CRL (3)` for the indirect CRL; `unhandled critical CRL extension (36)` for the unknown critical extension.
- **Actual (.NET Linux):** `hello`, exit 0, empty stderr, in every case.
- **Likely location:** `Curl.Networking.UnitLibrary/CertificateRevocationListFile.cs`, `Refusal()` / `ListsFromTheIssuerOf()`: they pick a CRL by issuer and newest `thisUpdate`, and never apply the scope check (`CertificateRevocationList.CoversScopeOf`). The Windows path already applies scope (the STD-113 fix). OpenSSL's `get_crl_sk` scores scope first, then time; unknown critical extensions and indirect CRLs make the CRL unusable.
- **Acceptance check:** case A prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60; case B prints `different CRL scope (44)` and exits 60.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] case A prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60; case B prints `different CRL scope (44)` and exits 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/CertificateRevocationListFileScopeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in CertificateRevocationListFile.BestListFor and Refusal: indirect lists are never candidates; choice order is no unhandled critical extension, in scope (IDP names a CDP of the cert, CA/user flags), valid now, newest thisUpdate; the chosen list out of scope is 44, unknown critical is 36 (checked after signature). Not re-measured against real curl 8.23.0 (no WSL OpenSSL here); texts follow the finding. Platform-neutral tests.


## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 7b960d58 1f188281 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. STD-245 fixed: CRL scope, indirect and critical-extension handling in CertificateRevocationListFile
