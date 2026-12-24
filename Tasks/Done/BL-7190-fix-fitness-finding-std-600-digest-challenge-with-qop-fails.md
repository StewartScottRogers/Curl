---
id: BL-7190
title: Fix fitness finding STD-600: Digest challenge with `qop=""` fails on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/DigestSspiChallenge.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7190 — Fix fitness finding STD-600: Digest challenge with `qop=""` fails on Windows

## Goal

Finding STD-600 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-600 [Low] (new): Digest challenge with `qop=""` fails on Windows

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed in one run (6 request variants). Digest. Windows.**
- **Set-up:** server answers 401 with `WWW-Authenticate: Digest realm="r", nonce="n1", qop=""`.
- **Repro:** `curl -q -sS --digest -u joe:secret http://127.0.0.1:P/a`
- **Expected:** 200, with a Digest reply that has no `qop` (`off`, `sys`).
- **Actual:** exit 94, `An authentication function returned an error`. The port on Linux equals its references.
- **Source:** the Windows Digest path in `Security/Authentication`; class not located.
- **Acceptance:** 200.

## Acceptance criteria

- [x] STD-600's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed on 2026-12-24 (lane 5). `DigestSspiChallenge` now reads an empty value as SSPI does, measured with curl 8.24.0 on Windows
(Windows' own curl agrees on the qop cases): a quoted empty value is ignored (`qop`, `algorithm`, `opaque` and unknown keys alike),
an empty `nonce` and any unquoted empty value are refused with exit 94. The built curl answers the finding's repro, exit 0.
Behaviour is matched, so no ADR. Curl.Authentication.UnitTests 1203 passed, Curl.Conformance.UnitTests 4712 passed, the 12 new
tests pass on Linux too; no failing member in the library.


## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f3e1f919 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
