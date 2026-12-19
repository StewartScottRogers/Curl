---
id: BL-6916
title: Fix fitness findings: RTSP connection reuse and -v lines differ from curl 8.24.0 (STD-509, 510)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/PoolingConnector.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspVerboseLines.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6916 - Fix fitness findings: RTSP connection reuse and -v lines differ from curl 8.24.0 (STD-509, 510)

## Goal

Findings STD-509, STD-510 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-509: RTSP reconnects after the server closed a kept connection; curl 8.24.0 reuses it and fails

- **Severity:** Low · **Confidence:** Confirmed · **Area:** RTSP connection reuse · **Platform:** Windows, Linux
- **Server:** a Python mock that answers `RTSP/1.0 200 OK\r\nCSeq: <n>\r\nContent-Length: 5\r\n\r\nhello` and then closes the socket.
- **Repro:** `curl -sv -m 4 rtsp://127.0.0.1:P/x rtsp://127.0.0.1:P/y -w "[%{exitcode},%{num_connects}]"`
- **Expected:** official curl 8.24.0 Windows: `hello[0,1]`, then `* Reusing existing rtsp: connection`, `> CSeq: 0`, `curl: (56) Recv failure: Connection was aborted`, `[56,0]`. byo-curl 8.24.0: the same, ending `curl: (52) Empty reply from server`, `[52,0]`.
- **Actual:** `* Connection 0 seems to be dead, terminating`, a new connection with `CSeq: 1`, `hello[0,1]`, exit 0.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/PoolingConnector.cs` (the dead-connection check, new in this build for HTTP/1.x), as used by `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs`.
- **Acceptance check:** the second URL prints `[56,0]` (Windows) or `[52,0]` (Linux), after a `Reusing existing rtsp: connection` line.

### STD-510: RTSP `-v` lines missing: "Server auth using" on the first request, and several reply-error lines

- **Severity:** Low · **Confidence:** Confirmed · **Area:** RTSP `-v` · **Platform:** Windows, Linux
- **Server:** Python RTSP mocks, one per port: (a) 401 Basic without `Authorization`, 200 with it; (b) `RTSP/1.0 101 Foo` followed by a 200 in the same write; (c) `RTSP/1.0 100 Continue` with `Content-Length: 3`, then `abc` and a 200; (d) `RTSP/1.0 100 Continue`, then silence.
- **Repro and expected (official curl 8.24.0 Windows, byo-curl 8.24.0):**
  1. `curl -sv -m 4 -u a:b rtsp://127.0.0.1:Pa/x` (and `--digest`): `* Server auth using Basic with user 'a'` (or `Digest`) before the first `> OPTIONS`.
  2. `curl -sv -m 4 rtsp://127.0.0.1:Pb/x`: `{ [52 bytes data]` before `* Empty reply from server`.
  3. `curl -sv -m 4 rtsp://127.0.0.1:Pc/x`: `< abcRTSP/1.0 200 OK` after `* Invalid status line`.
  4. `curl -sv -m 4 rtsp://127.0.0.1:Pd/x`: `* Operation timed out after N milliseconds with 0 bytes received` and `* closing connection #0` before the `curl: (28)` line.
  5. `--anyauth -u a:b` on (a): the blank `< ` line comes after `* setting size while ignoring`.
- **Actual:** the lines of 1–4 are missing; in 5 the port prints the blank `< ` line before `* Ignoring the response-body`. Exit codes and write-out match.
- **Likely location:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs` (around line 402 reports `ServerAuthUsing` only on the retry path), `RtspReplyReader.cs` (error paths b–d), `RtspVerboseLines.ReportIgnoredBody` (item 5's order).
- **Acceptance check:** the five `-v` outputs, ports and timings masked, equal curl 8.24.0's.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-509's acceptance check holds on the platforms it names.
- [x] STD-510's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Measured with `curlimages/curl:8.24.0` (ADR-1671). STD-509: curl 8.24.0 skips its peer-closed check for RTSP only (the same exchange over HTTP reports the connection dead), so `PoolingConnector` skips the ADR-1650 check for `rtsp` and `rtsps` keys. Curl on Windows prints `Reusing existing rtsp: connection`, `> CSeq: 0`, `hello[56,0]`; Linux reads the close as 52 through the same path. STD-510: the five cases are fixed as ADR-1671 lists; case 5 also needed the ignored 401 body to be neither written to stdout nor reported as `{ [N bytes data]`, which the finding did not name but curl 8.24.0 does not print. Verified live against a scripted server; Measure-CodeQuality: Curl.Original.Protocol.Rtsp.UnitLibrary and Curl.Networking.UnitLibrary 100/100, 0 failing members; every consumer test project passed in those runs. Not measured: whether FTP, POP3, IMAP or SMTP also skip curl 8.24.0's check, and `-H Authorization` beside `-u` for RTSP.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: d3f18cab 377b2a69 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. RTSP skips the pool's peer-closed check as curl 8.24.0 does; the STD-510 -v lines match curl 8.24.0 (ADR-1671)
