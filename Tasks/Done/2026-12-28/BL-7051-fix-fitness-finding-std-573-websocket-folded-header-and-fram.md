---
id: BL-7051
title: Fix fitness finding STD-573: WebSocket folded header and frame trace text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameTrace.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-27
---
# BL-7051 — Fix fitness finding STD-573: WebSocket folded header and frame trace text

## Goal

Finding STD-573 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-573: Small WebSocket text differences

- **Severity / confidence:** Low / Confirmed. **Area:** WebSocket output. **Platform:** folded header on both; the trace lines were checked on Windows.
- **Repro:** `curl -sS -m 4 -D head.txt --trace-config ws -v ws://127.0.0.1:P/`
- **Expected and actual:**
  - A folded header in the 101: curl writes one line, `X: a b`; the port keeps two lines.
  - Trace: curl prints `decoded head [...]` and `seen CLOSE from server, stop receiving`; the port prints `decoded decoded [...]`.
- **Likely source:** `WsFrameTrace.cs:42`; `WsUpgradeResponseReader`.
- **Acceptance check:** the `-D` file and those lines match curl.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found it again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-573 [Low] (NOT FIXED): Small WebSocket text differences

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** WebSocket output.
- **Set-up:** server's 101 holds `X: a\r\n b`, followed by a text frame and a close.
- **Repro:** `curl -sS -m 4 -D head.txt --trace-config ws -v ws://127.0.0.1:P/`
- **Expected:** one header line, `X: a b`; trace `decoded head [...]`.
- **Actual:** two lines; trace `decoded decoded [...]`.
- **Source:** `WsFrameTrace.cs:42`, `WsUpgradeResponseReader`.
- **Acceptance check:** both match.

## Acceptance criteria

- [x] STD-573's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-27 (session lane 5): both halves still reproduced. Fixed: continuation lines are unfolded (not into a colon-less header), `decoded head`, `auto PONG` once the ping is whole, no `buffered` line for a pong, `seen CLOSE from server`. `-D` file, `-v` and `--trace-config ws` lines equal curl 8.24.0 through curl.exe (Windows) and the linux-x64 build (folded heads). ADR-0370 amended. Commit 'fix(ws): BL-7051 ...'. Still different and filed apart: `%header{}` of a refused upgrade is empty.

## Log

- 2026-12-21: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 7377750e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52158782748 passed
