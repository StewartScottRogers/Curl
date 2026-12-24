---
id: BL-7195
title: Fix fitness finding STD-621: Jar cookies for a single-label domain are dropped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Cookies/Curl.Cookies.UnitLibrary/CookieStore.cs, Transfer/Cookies/Curl.Cookies.UnitLibrary/PublicSuffixList.cs, Transfer/Cookies/Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7195 — Fix fitness finding STD-621: Jar cookies for a single-label domain are dropped

## Goal

Finding STD-621 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-621 [Low] (new): Jar cookies for a single-label domain are dropped

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** Low / Confirmed. **Area:** cookie jar. **Platforms:** Windows, Linux.
- **Set-up:** any HTTP server on P. `jar` holds this tab-separated line: `.intranet  TRUE  /  FALSE  0  in  1`.
- **Repro:** `curl -sS -b jar --resolve intranet:P:127.0.0.1 http://intranet:P/`
- **Expected:** the request has `Cookie: in=1` (8.23.0 and 8.24.0). 8.24.0 keeps the entry as host-only.
- **Actual:** no `Cookie` header. `.test` does the same.
- **Likely source:** the public-suffix check applied when the jar is loaded.
- **Acceptance check:** the cookie is sent to `intranet`, and not to `a.intranet`.

## Acceptance criteria

- [x] STD-621's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in the commit `fix(cookies): BL-7195`, ADR-1872. Cause: `-b` loading followed curl 8.22.0 and dropped a public suffix cookie;
curl 8.24.0 keeps it host-only (measured: official Windows build and `curlimages/curl:8.24.0`). Built Curl sends `Cookie: in=1`
to `intranet` and nothing to `a.intranet` (Windows). Cookies tests 628 passed, 1 skipped on Windows and on Linux (sdk:10.0
container); Console 3983 and Conformance 4713 passed (Windows); library 100%/100%, 0 failing members. The touched file
`NetscapeCookieFile.cs` needed no change. `dotnet format` reports a final newline in the untouched
`CookieStoreTests.LoopbackThroughProxy.cs`.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ca275da6 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
