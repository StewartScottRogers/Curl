---
id: BL-7013
title: Fix fitness finding STD-540: An interim response is lost when the transfer then fails
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7013 — Fix fitness finding STD-540: An interim response is lost when the transfer then fails

## Goal

Finding STD-540 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-540: An interim response is lost when the transfer then fails (remainder of STD-478)

- **Severity / confidence:** Medium / Confirmed. **Area:** ws upgrade, HTTP/2, HTTP/3, HTTP/1.1. **Platform:** Windows and Linux for ws and HTTP/3.
- **Set-up:** mock that sends `HTTP/1.1 103 Info` with `Link: </a>`, then closes.
- **Repro:** `curl -sS -m 4 -D head.txt -w "[%{http_code} %{exitcode} %{size_header} %{size_request}]\n" ws://127.0.0.1:P/`
- **Expected:** `[103 52 33 N]` with N the request size, and `head.txt` holds the 103 head.
- **Actual:** `[000 52 0 0]` and an empty `head.txt`.
- **Exit codes that also differ on ws:**

| Mock reply | curl | Port |
|---|---|---|
| 103, then a garbage line | 8, `Invalid status line` | 1, `Received HTTP/0.9 when not allowed` |
| 103, then `HTTP/2 200` | 22, `Refused WebSocket upgrade: 200` | 1, `Unsupported HTTP version (2.0) in response` |
| `HTTP/2 101` first | 8, `Version mismatch (from HTTP/1 to HTTP/2)` | 1, `Unsupported HTTP version (2.0) in response` |

- **Other protocols:** a 103 followed by a failure also gives `000` and an empty `-D` file over HTTP/2 and HTTP/3. Over plain HTTP/1.1 a 103 followed by an `-m` timeout leaves the `-D` file empty.
- **Likely source:** `WsUpgradeResponseReader`; the response head reader used by `HttpProtocolHandler`.
- **Acceptance check:** the repro gives code 103, a non-zero header size and the 103 head in `head.txt`. The three table cases match curl.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-540's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- 2026-12-22 (lane 3): fixed in `fix(ws,http): BL-7013`, ADR-1756. Cause: the `ws` reader kept the reply's lines only for the head limits, and judged a status line only at the head's end with curl 8.21.0's refusals; the HTTP reader did not write the lines read to `-D` when `-m` ended the wait, and carried a `103` only with some failures. Replayed with the built `curl.exe` against curl 8.24.0 (official Windows build) on one stand-in: the acceptance repro, the table's three cases, `-m` waits over `ws` and HTTP/1.1, HTTP/2 closes and resets, HTTP/3 stall and reset give the same exit, `-w` line, stderr and `-D`. Left different: HTTP/3 FIN after a `103` (curl 56 from a library callback, Curl 95; in Known-Upstream-Curl-Defects), and the two cases filed as follow-ups. `touches` widened to `WsStatusLine.cs`, `WsUpgradeConnectLimit.cs`, the new `WsReceivedReplyHeads.cs`, `HttpResponseHeadReader.cs` and `HttpProtocolHandler.HeadExchange.cs`. Passed: Ws, Http and every test project that reaches them (Measure-CodeQuality's run, Conformance and Console included); both libraries inside the four gates. Not run: Linux (CI). `dotnet format` reports errors only that predate this change.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 985fed5d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51258512249 passed on Windows, Linux and quality; macOS tests are skipped
