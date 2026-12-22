---
id: BL-6979
title: Fix fitness finding STD-523: A reset, refused or closed CONNECT stream on an HTTP/2 proxy ends the whole run with exit 2
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2StreamResetException.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2GoAwayException.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6979 — Fix fitness finding STD-523: A reset, refused or closed CONNECT stream on an HTTP/2 proxy ends the whole run with exit 2

## Goal

Finding STD-523 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-523: A reset, refused or closed CONNECT stream on an HTTP/2 proxy ends the whole run with exit 2

- **Severity / confidence:** High / Confirmed. **Area:** `--proxy-http2`. **Platform:** Windows and Linux.
- **Set-up:** mock TLS proxy that negotiates h2. For host `bad.test` it answers CONNECT with RST_STREAM (REFUSED_STREAM). For other hosts it tunnels. `https://127.0.0.1:P2/ok` is a working h2 server.
- **Repro:** `curl -sS -m 5 -k -x https://127.0.0.1:P --proxy-insecure --proxy-http2 -w "[%{http_code} %{exitcode}]\n" https://bad.test/ https://127.0.0.1:P2/ok`
- **Expected:** stderr `curl: (56) Failure when receiving data from the peer`, output `[000 56]`, then `ok` and `[200 0]`. Final exit 0.
- **Actual:** stderr `curl: (2) HTTP/2 stream 1 was reset by the peer: RefusedStream.`, exit 2. No `-w` line is written and the second URL is never fetched.
- **Same result with:**
  - `-Z`, and `--retry 1 --retry-all-errors` (no retry happens).
  - GOAWAY with last stream 0: `HTTP/2 GOAWAY from the peer: NoError, last stream 0.`
  - The proxy closing the connection: `schannel: server closed abruptly (missing close_notify)` on Windows, `Unexpected TLS EOF (missing close_notify)` on Linux.
  - `-p http://...` with a reset in mid-tunnel: curl exits 56, the port 2.
- **Related:** a CONNECT reply without `:status` makes curl exit 56 at once with `process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed`. The port waits until `-m` and exits 28.
- **Likely source:** `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs`. `Http2StreamResetException`, `Http2GoAwayException` and the I/O failure are not turned into a transfer failure.
- **Acceptance check:** the repro prints both `-w` lines and exits 0. With only `https://bad.test/` it exits 56.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-523's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 55fb949c be179a8f 06ae493a c271975f efc6e1b7.
