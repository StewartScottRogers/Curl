---
id: BL-6234
title: Fix fitness finding STD-274: HTTP/2 over TLS opens more streams than the server's MAX_CONCURRENT_STREAMS, and a -Z download of 9 or more URLs hangs
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Curl.Protocol.Abstractions.UnitLibrary/IConnectionSession.cs, Curl.Networking.UnitLibrary/PoolingConnector.cs, Curl.Original.Protocol.Http.UnitTests/Http2SessionMaxConcurrentStreamsTests.cs, Curl.Networking.UnitTests/PoolingConnectorSettledLimitTests.cs]
model: opus
model: opus
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6234 — Fix fitness finding STD-274: HTTP/2 over TLS opens more streams than the server's MAX_CONCURRENT_STREAMS, and a -Z download of 9 or more URLs hangs

## Goal

STD-274 from the outside fitness review of 2026-12-02T1448 no longer reproduces: HTTP/2 over TLS opens more streams than the server's MAX_CONCURRENT_STREAMS, and a -Z download of 9 or more URLs hangs. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (the run never ends without `-m` or a kill) · **Confidence:** Confirmed (Windows hung in 15 of 18 runs with 12+ parallel, Linux 3 of 5) · **Area:** HTTP/2 multiplexing with `-Z`, Windows and Linux.
- **Server:** `docker run -d --name lt -p 127.0.0.1:44100:80 -p 127.0.0.1:44101:443 curlreview/lighttpd:1`, then `docker cp lt:/certs/ca.crt lt-ca.crt`. lighttpd sends `MAX_CONCURRENT_STREAMS: 8`; `big.txt` is 98890 bytes.
- **Repro:** `timeout 40 curl -sS -Z --cacert lt-ca.crt -o "b#1.txt" "https://localhost:44101/big.txt?[1-30]" -w "%{exitcode}"` (on Windows add `--ssl-no-revoke`). Narrower: `--parallel-max 12` with `[1-12]`.
- **Expected (REF2 8.18):** 30 transfers, exit 0, every file 98890 bytes, 4 of 4 runs; REF2 respects the limit (2 connections for 12 URLs). With `--http1.1`, and against Caddy's HTTP/2, the port also completes.
- **Actual (.NET):** the run hangs until killed (rc 124) with 0–7 transfers done. `--trace-ascii t.txt --trace-config http/2` shows `[HTTP/2] [0] MAX_CONCURRENT_STREAMS: 8`, yet streams 1 to 23 (12 streams) are opened on one connection; eight files stall at 65500 bytes. `--parallel-max 8` always completes; 9 hangs sometimes; 12 and 16 almost always.
- **Likely location:** `Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs`: the stream-admission check (~lines 159 and 490, `Frames.PeerSettings.MaxConcurrentStreams ?? int.MaxValue`) runs before the server's first SETTINGS frame is read, so every waiting transfer is admitted. Also check queueing in `Curl.Engine.UnitLibrary/ManagedMultiTransfer.Queueing.cs`.
- **Acceptance check:** the repro exits 0 within 10 seconds in 10 of 10 runs on Windows and Linux, and a trace shows at most 8 open streams per connection at any time.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 0 within 10 seconds in 10 of 10 runs on Windows and Linux, and a trace shows at most 8 open streams per connection at any time.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Http.UnitTests/Http2SessionMaxConcurrentStreamsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced on this branch first (Windows, `curlreview/lighttpd:1` on 127.0.0.1:44235): the 30-URL repro hung until
  `timeout 40` with 8 files short; with `--parallel-max 12 [1-12]` and `--trace-config http/2` all 12 HEADERS (streams
  1-23) went out before the server's `SETTINGS` (MAX_CONCURRENT_STREAMS 8) was read.
- Cause: not the admission check in `Http2Session` itself but the pool. The handler hands its session to the connection
  (`TryHoldSession`) before the first request; `PoolingConnector.SessionHeld` woke every `-Z` transfer waiting to
  multiplex at once, and the session's limit was still "unlimited", so all of them joined and opened streams.
- Reference measured (the Windows reference has no HTTP/2, so the Linux one, WSL Ubuntu curl 8.18.0 OpenSSL/nghttp2,
  as the finding did): `--trace-config http/2,ids` shows transfer 0 open stream 1, read the server's SETTINGS
  (`notify MAX_CONCURRENT_STREAMS: 8`), and only then transfers 1-7 `Multiplexed connection found`; transfer 8
  `MAX_CONCURRENT_STREAMS reached, skip (8)` and opens a second connection.
- Fix: `IConnectionSession.ConcurrentTransferLimitSettled` (default: completed). `Http2Session` completes it when the
  server's first SETTINGS is read, or when it shuts down. The pool shares no connection whose session is unsettled, and
  `SessionHeld` wakes the waiting transfers only once it settles - as curl does.
- Measured after the fix, 10 of 10 runs each: Windows (Debug build) exit 0, 30 of 30 files 98890 bytes, 1.1-2.9 s;
  Linux (linux-x64 publish run in WSL Ubuntu) exit 0, 30 of 30 files, 1.1-1.8 s. A trace of the 30-URL repro on both
  shows at most 8 open streams per connection (8, 8, 8, 6 over four connections).
- Seen, not fixed here: the `ids` connection numbers read 0, 8, 16/15, 24/26 where curl numbers them 0, 1, 2, 3; and
  one pre-fix traced run ended `curl: (2) Specified argument was out of the range of valid values.` with interleaved,
  NUL-padded trace output (not seen again after the fix).

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: ba912f26 20d7a7e6 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. A -Z download of 30 URLs from lighttpd (MAX_CONCURRENT_STREAMS 8) exits 0 in about 1-3 s, 10 of 10 on Windows and Linux, at most 8 streams per connection
