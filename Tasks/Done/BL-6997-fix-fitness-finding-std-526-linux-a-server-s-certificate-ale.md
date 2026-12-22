---
id: BL-6997
title: Fix fitness finding STD-526: Linux: a server's certificate alerts give different exit codes with and without `-v`
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6997 — Fix fitness finding STD-526: Linux: a server's certificate alerts give different exit codes with and without `-v`

## Goal

Finding STD-526 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-526: Linux: a server's certificate alerts give different exit codes with and without `-v`

- **Severity:** Medium. **Confidence:** Confirmed (more than 3 runs). **Area:** TLS alerts. **Platform:** Linux.
- **Server:** a mock that reads the ClientHello and answers `15 03 03 00 02 02 2d` (alert 45) or `15 03 03 00 02 02 74` (alert 116).
- **Repro:** `curl -sS -k https://localhost:P/`, then the same with `-v` or `--trace-ascii /dev/null`.
- **Expected (Linux reference builds):** with or without `-v`:
  - alert 45: `curl: (60) SSL certificate verification failed`, exit 60
  - alert 116: `curl: (98) TLS cert problem: error:0A00045C:SSL routines::tlsv13 alert certificate required`, exit 98
- **Actual:**
  - alert 45: exit 35 without `-v` (`error:0A000415:SSL routines::ssl/tls alert certificate expired`), exit 60 with `-v`. BL-6971 / ADR-1673 fixed only the hand-built route.
  - alert 116: exit 35 in both modes.
- **Likely source:** the `SslStream` route in `SslStreamTlsProvider.cs`; `TlsFailureMessages.cs` (`OpenSslHandBuiltHandshakeExitCode`, `OpenSslSslConnectError`).
- **Acceptance check:** alert 45 exits 60 and alert 116 exits 98, with and without `-v`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-526's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: only the hand-built client (selected by `-v`) read a `certificate_expired` alert as exit 60; the `SslStream` client and the hand-built one for `certificate_required` gave exit 35. Fix: `TlsFailureMessages` tells the two received alerts apart by OpenSSL's reason code on both clients (ADR-1711), and `TlsFailureEcho` echoes the exit 98 line under `-v`. The commit is the `fix(tls): BL-6997` one.
- Measured: curl 8.24.0 (`curlimages/curl:8.24.0`) and Curl's Debug build in `mcr.microsoft.com/dotnet/sdk:10.0`, both real Linux containers, against a PowerShell server answering the ClientHello with the alert. Alerts 45 and 116 now give identical stderr and exit code, with and without `-v`. Not run: macOS, and a published native-AOT Linux binary.
- Gate: 100% line and branch from the projects run before the gate run was stopped at a `Libcurl.UnitTests` testhost that used no CPU for 12 minutes; the one failing member (`TlsFailureEcho.IsEchoed`, complexity 12) was then fixed, and the changed members pass on `Curl.Networking.UnitTests`' own coverage.
- Follow-up: BL-7095 (OpenSSL 3.0 "sslv3 alert" wording).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: bf426531 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51153840884 (6589ce7658) passed build, fast tests and quality on Windows and build and tests on Linux. macOS is not yet run: no runner was free.
