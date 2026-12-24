---
id: BL-7203
title: Fix fitness findings STD-613, STD-620: a tab in an absolute redirect URL, and cookies in a 1xx response
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7203 — Fix fitness findings STD-613, STD-620: a tab in an absolute redirect URL, and cookies in a 1xx response

## Goal

Findings STD-613, STD-620 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-613 [Low] (new): An absolute redirect URL containing a tab is refused

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Low. **Confidence:** Confirmed. **Area:** `-L`. **Platforms:** Windows, Linux.
- **Set-up:** `/t` answers `302` with `Location: http://127.0.0.1:P/a<TAB>b`.
- **Repro:** `curl -sS -L U/t`
- **Expected:** second request `GET /a%09b`, exit 0.
- **Actual:** `curl: (3) The redirect target URL could not be parsed: Malformed input to a URL function`, exit 3. A tab in the query fails too. `/a<TAB>b` and `//host/a<TAB>b` work.
- **Likely source:** not located; the redirect URL parser's absolute-URL branch.
- **Acceptance:** exit 0 and `GET /a%09b`.

### STD-620 [Low] (new): Cookies in a 1xx response are stored and sent

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** Low / Confirmed. **Area:** cookies. **Platforms:** Windows, Linux.
- **Set-up:** server sends `HTTP/1.1 103 Early Hints` with `Set-Cookie: eh=1`, then 200 with `Set-Cookie: fin=1`.
- **Repro:** `curl -sS -c jar http://127.0.0.1:P/ http://127.0.0.1:P/2`
- **Expected (8.24.0):** the second request sends `Cookie: fin=1`; the jar holds only `fin`.
- **Actual:** the second request sends `Cookie: fin=1; eh=1`; the jar holds both. A `100` response does the same.
- **Note:** new behaviour in 8.24.0; curl 8.23.0 acts like the port.
- **Likely source:** the 1xx head handling in `HttpProtocolHandler`.
- **Acceptance check:** the jar holds only `fin`.

## Acceptance criteria

- [x] STD-613's acceptance check holds on the platforms it names.
- [x] STD-620's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Session lane 5, 2026-12-24. Both reproduced on the built curl; fixed in the commit `fix(http): BL-7203 ...`. No ADR: behaviour matched to curl 8.24.0 (Windows and Linux), so nothing was decided.
- STD-613 cause: `RedirectFollower` refused any raw control byte or DEL in an absolute target (CGR-061, curl 8.22.0). curl 8.24.0 follows one after the authority percent-encoded (tab, 0x01, 0x1F, DEL); it is refused now only in the authority.
- STD-620 cause: `HttpProtocolHandler` handed every head's headers to the cookie, Alt-Svc and HSTS stores. A 1xx head's go to none now, as curl 8.24.0 does.
- Left different, filed as a follow-up: a tab or DEL in the host or user gives `Malformed input to a URL function` where curl says `Bad hostname` / `Bad user` (same exit 3); after a 101 with `Location`, `%{redirect_url}` is set where curl leaves it empty.
- Gates: no failing member among those changed; the 4 (Http) and 16 (Core) own-tests failures are in members this task did not change. The solution-wide build and test were not run.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 279fcb1c 28a2ea61 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51576185428 passed
