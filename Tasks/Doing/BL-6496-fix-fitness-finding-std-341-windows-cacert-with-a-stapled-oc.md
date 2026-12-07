---
id: BL-6496
title: Fix fitness finding STD-341: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Security/Tls/Curl.Tls.UnitTests/FitnessStd341Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6496 — Fix fitness finding STD-341: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts

## Goal

STD-341 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-341`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs, direct and through an HTTPS proxy) · **Area:** HTTPS revocation, Windows build. The port is the stricter side; recording the stricter choice in an ADR is an acceptable fix.
- **Case 1:** leaf `ld` under intermediate `intOK` with a dead CDP; the server staples a "good" response signed by a delegated responder that **root** issued (EKU OCSPSigning, id-pkix-ocsp-nocheck, certificate included in the response), not by intOK. `curl-port -sS -o NUL --cacert root.pem https://localhost:<p>/` exits 60 "the revocation status is unknown"; curl-ref exits 0.
- **Case 2:** leaf under intermediate `intRev`, listed revoked on intRev's reachable CRL; the server staples a "good" response signed by intRev. The port exits 60 "…has been revoked"; curl-ref exits 0 (also with `--ssl-revoke-best-effort` and through `-x https://`).
- **Likely location:** `OcspStapleVerifier.IsDelegatedBy`, and `ServerCertificateVerification.WithoutUnavailableRevocationAGoodStapleAnswers`.
- **Acceptance check:** both cases exit 0, or an ADR records the stricter behaviour.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] both cases exit 0, or an ADR records the stricter behaviour.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd341Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 1510836b 0aeb08c7 06ae493a efc6e1b7.
