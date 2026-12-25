---
id: BL-7168
title: Fix fitness finding STD-595: `--cert-status` accepts old OCSP staples
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7168 — Fix fitness finding STD-595: `--cert-status` accepts old OCSP staples

## Goal

Finding STD-595 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-595 [Medium] (new): `--cert-status` accepts old OCSP staples

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Medium, Confirmed. OCSP. Linux.**
- **Set-up:** `openssl s_server -cert leaf.pem -key leaf.key -status_file resp.der -www`, where `resp.der` is "good", `thisUpdate` is 5 days ago and `nextUpdate` is in the future.
- **Repro:** `curl -q -sS -m 8 --cacert root.pem --cert-status https://localhost:P/`
- **Expected:** exit 91, `OCSP response has expired`. The references accept 3.9 days and refuse 4.1.
- **Actual:** 200, exit 0, also at 30 and 400 days, on TLS 1.2 and 1.3.
- **Source:** `OcspStapleVerifier.cs`; ADR-0173 chose "no maximum age".
- **Acceptance:** 5 days gives exit 91; 3 days gives 200.

## Acceptance criteria

- [x] STD-595's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 3 on 2026-12-23 in e00030dee1 (ADR-1823, amends ADR-0173).

- Cause: `OcspStapleVerifier` had no maximum age. `--cert-status` now refuses a response whose `thisUpdate` is more than four days old, with no
  leeway. Schannel's own revocation check of a staple keeps no maximum age.
- Reference curl 8.24.0 (Windows build): 3 days 23 h 57 min is taken, 4 days 3 min refused, with or without `nextUpdate`; a revoked response of 5 days is `expired` too.
- End to end with the built Linux curl in a container, TLS 1.2 and 1.3: 3, 3.9 and just under 4 days give 200; just over 4, 4.1, 5 and 30 days give exit 91
  `OCSP response has expired`. On Windows the same over `--http3` falling back to TCP (exit 56, as the reference).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4e05ec6b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
