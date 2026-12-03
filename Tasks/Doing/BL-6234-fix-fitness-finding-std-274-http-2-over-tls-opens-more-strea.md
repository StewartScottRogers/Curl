---
id: BL-6234
title: Fix fitness finding STD-274: HTTP/2 over TLS opens more streams than the server's MAX_CONCURRENT_STREAMS, and a -Z download of 9 or more URLs hangs
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Curl.Engine.UnitLibrary/ManagedMultiTransfer.Queueing.cs, Curl.Original.Protocol.Http.UnitTests/Http2SessionMaxConcurrentStreamsTests.cs]
model: opus
model: opus
requirement: none
created: 2026-12-02
completed:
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

- [ ] the repro exits 0 within 10 seconds in 10 of 10 runs on Windows and Linux, and a trace shows at most 8 open streams per connection at any time.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Http.UnitTests/Http2SessionMaxConcurrentStreamsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: ba912f26 20d7a7e6 06ae493a efc6e1b7.
