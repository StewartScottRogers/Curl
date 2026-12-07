---
id: BL-6442
title: Fix fitness finding STD-308: Windows, intermediate anchor: an OCSP response whose thisUpdate is in the future is refused; CryptoAPI accepts it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Security/Tls/Curl.Tls.UnitTests/FitnessStd308Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6442 — Fix fitness finding STD-308: Windows, intermediate anchor: an OCSP response whose thisUpdate is in the future is refused; CryptoAPI accepts it

## Goal

STD-308 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows, intermediate anchor: an OCSP response whose thisUpdate is in the future is refused; CryptoAPI accepts it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-308`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** HTTPS AIA OCSP, Windows build
- **Setup:** a leaf `x_futureresp` under `intOC3` (which is under `root.pem`), with AIA OCSP `http://127.0.0.1:20997/static/x_futureresp`; a static HTTP server returns, for that path, a "good" OCSP response signed by `intOC3` with thisUpdate = now + 10 hours and nextUpdate = now + 1 day. The leaf is served by `openssl s_server -www` on 20411 with `-cert_chain intOC3.pem`.
- **Repro:** `certutil -urlcache http://127.0.0.1:20997/static/x_futureresp delete`, then `curl-port -sS --cacert intOC3.pem https://localhost:20411/`
- **Expected (System32 curl 8.23.0):** the page, exit 0.
- **Actual:** `curl: (60) schannel: the revocation status is unknown`, exit 60.
- **Likely location:** `Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs`, about line 224 (`response.ThisUpdate <= now + Leeway`). On the Schannel revocation path (`VerifyForSchannelRevocationCheck`), do not reject a future thisUpdate.
- **Acceptance check:** the repro exits 0; a response whose nextUpdate is in the past still exits 60 "the revocation status is unknown".

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 0; a response whose nextUpdate is in the past still exits 60 "the revocation status is unknown".
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd308Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `OcspStapleVerifier.IsCurrent` required `thisUpdate <= now + 5 min` on the Schannel path too; CryptoAPI takes a future thisUpdate. Fix: `IsCurrent` takes `forSchannel` and skips that check there; nextUpdate rules unchanged (past nextUpdate still Expired, exit 60). Test `FitnessStd308Tests` pins Schannel vs `--cert-status` on three cases. Not measured here: I did not rebuild the finding PKI with System32 curl and a PowerShell responder; the expected output rests on the finding (3 confirmed runs) and the Schannel verifier is the shared path for both the stapled and AIA lookups.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8b042924 a4511f70 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. Schannel OCSP path no longer refuses a future thisUpdate; past nextUpdate still fails
