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
completed: 2026-12-06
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

- [x] both cases print `unable to get certificate CRL (3)` and exit 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd312Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: OpenSSL's get_crl_sk never picks a delta list, or a list whose authority key identifier (key id, serial) does not fit the issuer, as the list for a certificate. Curl picked them and then refused with `different CRL scope (44)` and `CRL signature failure (8)`. Fix: `CertificateRevocationListFile.BestListFor` skips delta lists and lists failing the new `AuthorityKeyFits` (read by `RevocationListScope`, mirroring x509_check_akid: key id compared only when the issuer has a subject key id, serial only when the list names one).

Measured: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` against a Git-openssl PKI (root, int1, leaf; an int1 delta CRL with a critical DeltaCRLIndicator; an int1-named CRL signed by another key with that key's AKI) served by `openssl s_server` on the host: both cases print `unable to get certificate CRL (3)` and exit 60. Not run: Curl's own binary against the same server (the unit tests call `Refusal` directly). Only the OpenSSL build loads `--crlfile` (Schannel ignores it), so the Windows answer is unchanged and the tests are platform-neutral.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 652c7cf7 fcd9a73f 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. Delta lists and lists whose authority key id fits no issuer are never candidates; both cases give unable to get certificate CRL (3), measured in curl 8.23.0 byo-curl
