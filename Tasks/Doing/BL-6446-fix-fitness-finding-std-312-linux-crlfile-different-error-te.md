---
id: BL-6446
title: Fix fitness finding STD-312: Linux `--crlfile`: different error text for a lone delta CRL and for a CRL whose authority key ID does not match its issuer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CertificateRevocationListFile.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd312Tests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6446 — Fix fitness finding STD-312: Linux `--crlfile`: different error text for a lone delta CRL and for a CRL whose authority key ID does not match its issuer

## Goal

STD-312 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Linux `--crlfile`: different error text for a lone delta CRL and for a CRL whose authority key ID does not match its issuer. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-312`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs, plus curl 8.23.0 in the byo-curl container) · **Area:** `--crlfile`, Linux build
- **PKI and server:** root → int1 → leaf1; `openssl s_server -www` on 21001 sends leaf1 + int1.
- **Repro:**
  - Case 1: `cat root.crl.pem i_delta_empty.crl.pem > y.pem` (an int1 CRL with a critical DeltaCRLIndicator), then `curl-port -sS -o /dev/null --cacert root.pem --crlfile y.pem https://localhost:21001/`
  - Case 2: the same with `i_badsig_empty.crl.pem`, a CRL naming int1 as issuer but signed by another key, with that key's AKI.
- **Expected (curl 8.23.0 with OpenSSL, byo-curl container):** both `curl: (60) SSL certificate OpenSSL verify result: unable to get certificate CRL (3)`.
- **Actual:** case 1 prints `different CRL scope (44)`; case 2 prints `CRL signature failure (8)`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/CertificateRevocationListFile.cs` (CRL selection): a delta CRL, or a CRL whose AKI does not match the issuer, should count as "no CRL found" (3).
- **Acceptance check:** both cases print `unable to get certificate CRL (3)` and exit 60.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] both cases print `unable to get certificate CRL (3)` and exit 60.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd312Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 652c7cf7 fcd9a73f 06ae493a efc6e1b7.
