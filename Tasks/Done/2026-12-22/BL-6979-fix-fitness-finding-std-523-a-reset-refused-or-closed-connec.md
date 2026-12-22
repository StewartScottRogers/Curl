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
completed: 2026-12-22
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

- [x] STD-523's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: `Http2StreamResetException`, `Http2GoAwayException`, `Http2ProtocolException` and `HpackDecodingException` are not
`IOException`s, and failed reads during the CONNECT were not turned into a `ConnectResult`, so both reached the console's
last-resort handler: exit 2, no `-w`, no further URL. Confirmed on the claimed tree for every form the finding lists.

Measured 2026-12-22 against a mock TLS proxy that negotiates h2 (C#, 127.0.0.1, kept outside the repository), with curl 8.24.0
(official Windows LibreSSL build, and `curlimages/curl:8.24.0`, OpenSSL 3.5.10) and with this tree's `curl` on Windows and, in the
`dotnet/sdk:10.0` container, on Linux. The table is in ADR-1686. After the fix:

- The repro prints `[000 56]`, `ok`, `[200 0]` and exits 0; `https://bad.test/` alone exits 56. `-Z` gives the same lines and exit 56,
  as curl's does. `--retry 1` does not retry and `--retry 1 --retry-all-errors` retries once, as curl does.
- RST_STREAM (error 0, 2, 7, 8), GOAWAY with last stream 0, a close with and without `close_notify`, a TCP reset, a reply without
  `:status` and a reset in mid-tunnel (`-p http://` and in the target's TLS handshake) give curl's exit code and text on both platforms.
- Left different, exit 28 in curl: a proxy that ends the stream with END_STREAM, sends DATA before its answer, or a header block that
  cannot be decoded (ADR-1686). On Linux a tunnel closed with `close_notify` after the target's handshake is exit 56 in both, but
  curl's text is `OpenSSL SSL_read: SSL_ERROR_SYSCALL, errno 0` and ours is `Failure when receiving data from the peer`.

Found, not fixed here: an upload of more than 64 KiB through an HTTP/2 tunnel (`-T big -p http://...`) ends the run with exit 2,
`This method may not be called when another read operation is pending.`, because the tunnel's write reads the proxy's frames for window
while the handler's own read is pending. curl uploads it. An upload whose tunnel is reset can meet the same race.

Quality: the four changed libraries (`Curl.Protocol.Abstractions`, `Curl.Http2`, `Curl.Networking`, `Curl.Original.Protocol.Http`) have 0 failing
members in `Measure-CodeQuality.ps1 -SkipTestRun`, scored on the coverage of 13 test projects that reach them, not of every one: a
library's coverage is the merge of its reports, so the rest could only add to it.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 55fb949c be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. A CONNECT stream that an HTTP/2 proxy ends fails only its own transfer (0f13ed4c0b, ADR-1686); the CI hang seen there is BL-7071. CI run 51042655719 (68acf30af4; build, tests on all three systems and quality passed, two macOS side jobs were cancelled) passed build, tests (Windows, Linux, macOS) and quality.
