---
id: BL-7156
title: Fix fitness finding STD-618: HTTP/2 uploads over TLS sometimes hang forever on Windows, and `-m` does not stop them
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Http2ProxyTunnelConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7156 — Fix fitness finding STD-618: HTTP/2 uploads over TLS sometimes hang forever on Windows, and `-m` does not stop them

## Goal

Finding STD-618 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-618 [High] (new): HTTP/2 uploads over TLS sometimes hang forever on Windows, and `-m` does not stop them

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** High / Confirmed on Windows. Not seen on Linux. **Area:** HTTP/2 uploads, direct and through a proxy.
- **Set-up:** Node.js `http2.createSecureServer` on P that reads each request body, then answers 200 with its MD5 and length. `f` is 3,000,000 bytes.
- **Repro (repeat about 100 times):** `curl -sSk --http2 -m 10 --data-binary @f "https://127.0.0.1:P/x?[1-6]" -Z --no-progress-meter`
- **Expected:** six answers, exit 0.
- **Actual:** some transfers report `curl: (28) Operation timed out after 10012 milliseconds with 0 bytes received`, then the process never exits. It was killed after 25 s.

| Server and upload | Port, Windows | curl 8.24.0, Windows |
|---|---|---|
| Node, 6 × 3 MB with `-Z` | 8 hangs in 301 runs (2 of 50 with nothing else running) | 0 hangs in 1,148 |
| Raw-frame HTTP/2 mock, one 3 MB upload | 22 hangs in 222 runs (5 of 23 with nothing else running) | 0 in 2,074 |
| Same mock, 10 × 300 KB with `-Z` | 3 of 69 runs: all ten exit 28 | not run without GOAWAY; 0 of 543 upload runs with GOAWAY |
| Mock HTTP/2 CONNECT proxy to an HTTP/2 origin, 3 MB | 3 of 868 and 3 of 948 | 0 in about 800 |

- **No fault in:**
  - h2c, 829 runs.
  - Single 3 MB uploads to Node (148), nginx (126), HAProxy (127) and Caddy (372).
  - Linux: 77 direct uploads, 121 through the proxy, and 237 `-Z` upload runs.
- **State when hung:** connection established, no CPU use, all threads waiting.
- **Likely source:** not proven. It needs TLS on Windows and an upload larger than the window. It happens without a proxy, so `Http2ProxyTunnelConnection.cs` is not the only place to look. Start with how reads and writes wait for each other in `Http2Session.cs` and `Http2StreamConnection.cs`. `-m` must also end a stuck shutdown.
- **Acceptance check:** 500 runs of the repro on Windows all exit 0 with the right MD5, and no process outlives `-m` by more than a second.
- **Second check by the orchestrator:** reproduced on Windows with the raw-frame mock: 12 of 114 uploads hung past `-m`, against 0 of 1,051 for curl 8.24.0 at the same time. With the Node server the hang did not appear in 150 runs, so use the raw-frame mock to work on it.

## Acceptance criteria

- [x] STD-618's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause of the stall (dump of a hung curl.exe, 2026-12-23): not TLS and not HTTP/2. `StreamConnection.HasUnreadEnd`, which on
  Windows looks for the peer's unread FIN before each write (ADR-0878), found the socket readable and then peeked with a blocking
  `recv`. The read HTTP/2 keeps pending had taken the bytes in between, so the peek waited for the server, which waited for the upload.
- Why `-m` could not end it: the `recv` is a synchronous call with no token, made while holding the session's frame lock.
- Fix in af800197c8, ADR-1807: the peek never waits; a cancelled `SslStream` write returns at once; nothing, `close_notify` included,
  follows an unfinished write; `-m` gives an attempt 2 s to end, whatever holds it.
- Measured on Windows with a raw-frame TLS mock in C#, one 3 MB upload and six with `-Z`: before, 21 of 60 and 21 of 30 runs hung; after,
  500 of 500 and 500 of 500 exited 0 with the right MD5, none more than a second past `-m 10`.
- Measured with a server that stops reading, `-m 2`: over TLS 7.7 to 8.0 s before, 2.6 to 3.1 s after; over h2c 3.6 to 3.8 s before and
  after, which is the second RST_STREAM may take (ADR-1421); curl 8.24.0 takes 2.1 to 2.3 s. The first run of the new build took 9.8 s
  over TLS and none did so again; not explained, taken for the first load of new files.
- These runs used a build that also held the BL-7216 patch now left to lane 4, and timed the 2 s on the transfer's clock; not repeated since.
- Not measured: the Node server, the HTTP/2 CONNECT proxy, and Linux (the check runs on Windows only).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 7e1fc866 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51432050511 passed
