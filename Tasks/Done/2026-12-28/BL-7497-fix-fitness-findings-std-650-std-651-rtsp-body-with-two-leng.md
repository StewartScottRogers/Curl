---
id: BL-7497
title: Fix fitness findings STD-650, STD-651: RTSP body with two length headers, and counters of a rejected reply
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7497 — Fix fitness findings STD-650, STD-651: RTSP body with two length headers, and counters of a rejected reply

## Goal

STD-650, STD-651 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-650 [Low] (new): RTSP reply with both Transfer-Encoding: chunked and Content-Length: the port writes a body curl does not

- Confidence: Confirmed
- Protocol/area: rtsp (Windows)
- Repro: server reads the request and sends `RTSP/1.0 200 OK\r\nCSeq: 1\r\nTransfer-Encoding: chunked\r\nContent-Length: 2\r\n\r\nhi`, then closes. `curl -sS -m 3 -w "[%{size_download}]" rtsp://127.0.0.1:P/a`
- Expected (curl 8.24.0): `[0]`, exit 0.
- Actual: `hi[2]`, exit 0.
- Likely location: RtspReplyReader.cs.
- Acceptance check: output is `[0]`.

### STD-651 [Low] (new): RTSP write-out counters are 0 when the reply is rejected

- Confidence: Confirmed
- Protocol/area: rtsp, -w (Windows)
- Repro: server sends `RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: abc\r\n\r\nhi`. `curl -sS -m 3 -w "[%{response_code},%{size_header},%{num_headers}]" rtsp://127.0.0.1:P/a`. Second case: the reply holds a header `X: ` followed by 120000 `a` characters.
- Expected (curl 8.24.0): first `[200,26,1]`, exit 8; second `[200,26,1]`, exit 100. With `Content-Length: 2` then `Content-Length: 3`, `[200,45,2]`.
- Actual: `[200,26,0]`; `[000,0,0]`; `[200,45,0]`. Messages and exit codes match.
- Likely location: RtspProtocolHandler.cs, the transfer report on failure.
- Acceptance check: the write-out values match.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-650's acceptance check holds on the platforms it names.
- [x] STD-651's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Fixed in bcfa3b248d. Cause: Transfer-Encoding was not read, so Content-Length gave a chunked reply a body; a refused head's
report dropped its header lines, and the head-too-large failure dropped status and size too. Measured against curl 8.24.0 on
Windows and on Linux (byo-curl, identical). CI run 52234041125 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e9a879a1 c8d7974d 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
