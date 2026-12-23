---
id: BL-7011
title: Fix fitness finding STD-538: WebSocket upgrade heads over 100 KB are refused, and curl's 300 KB total limit is missing
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsTransferException.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7011 — Fix fitness finding STD-538: WebSocket upgrade heads over 100 KB are refused, and curl's 300 KB total limit is missing

## Goal

Finding STD-538 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-538: WebSocket upgrade heads over 100 KB are refused, and curl's 300 KB total limit is missing

- **Severity / confidence:** Medium / Confirmed. **Area:** WebSocket upgrade. **Platform:** Windows and Linux.
- **Repro:** `curl -sS -m 4 -w "[%{http_code} %{exitcode}]\n" ws://127.0.0.1:P/`

| Mock reply | curl 8.24.0 | Port |
|---|---|---|
| 101 with four 50 KB headers, then text frame `x` and a close | `x[101 0]` | `[000 100]`, `A value or data field grew larger than allowed` |
| 404 with 200 KB of headers | exit 22, `Refused WebSocket upgrade: 404` | exit 100, same text as above |
| Several 1xx heads totalling 360 KB, then a valid 101 | exit 56, `Too large response headers: 360154 > 307200` | exit 0, accepted |

- **Likely source:** `WsUpgradeResponseReader.MaximumHeadLength = 102400`. It limits the whole head; curl limits the total to 307200.
- **Acceptance check:** all three cases give curl's exit code and text.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-538's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 3): fixed in `fix(ws): BL-7011` (4b2afbd13a before rebase). Cause: `WsUpgradeResponseReader` limited each head to 102400 bytes; the limits are now 102399 bytes a line (exit 100) and 307200 bytes over all heads (exit 56), and the lines read are reported, written to `-D` and counted in `%{size_header}`, so `touches` widened to `WsProtocolHandler.cs` and `WsTransferException.cs`. The three cases replayed with the built `curl.exe` on Windows print the same `-w` line, stderr and `-D` size as Git for Windows curl 8.22.0 (no 8.24.0 binary was to hand; 360184 differs from the finding's 360154 only by the mock's header sizes). Passed: Ws 464 (5 skipped), Conformance 4710; library inside the four gates. Not run: Linux (CI). `dotnet format` reports a charset error on `WsProtocolHandler.cs`, whose byte order mark was there before. No ADR: parity with curl.
- 2026-12-22 (lane 3 recheck): the three cases through the built `curl.exe` and curl 8.24.0 (official Windows build) give the same exit code, stdout, stderr and `-D` size (200096, 200074, 360184).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: ba394a0d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
