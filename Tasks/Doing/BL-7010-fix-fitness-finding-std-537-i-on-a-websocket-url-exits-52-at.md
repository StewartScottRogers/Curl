---
id: BL-7010
title: Fix fitness finding STD-537: `-I` on a WebSocket URL exits 52 at once when the server stays open after 101
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7010 — Fix fitness finding STD-537: `-I` on a WebSocket URL exits 52 at once when the server stays open after 101

## Goal

Finding STD-537 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-537: `-I` on a WebSocket URL exits 52 at once when the server stays open after 101

- **Severity / confidence:** Medium / Confirmed. **Area:** ws and wss. **Platform:** Windows and Linux. This is the item left untested last time.
- **Set-up:** mock that sends a valid 101 with the correct `Sec-WebSocket-Accept`, then sends nothing and keeps the connection open.
- **Repro:** `curl -sS -m 4 -I -w "[%{http_code} %{exitcode}]\n" ws://127.0.0.1:P/`
- **Expected:** `[101 28]` after 4 seconds, stderr `curl: (28) Operation timed out after 4000 milliseconds with 0 bytes received`.
- **Actual:** `[101 52]` at once, stderr `curl: (52) Empty reply from server`.
- **Likely source:** `WsProtocolHandler.EndWithoutFrames` in `Curl.Original.Protocol.Ws.UnitLibrary`. Its comment says it follows curl 8.21.0 (BL-788); the target is now 8.24.0.
- **Acceptance check:** the repro waits for `-m` and exits 28 for ws and wss.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-537's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 829f9e32 be179a8f 06ae493a c271975f efc6e1b7.
