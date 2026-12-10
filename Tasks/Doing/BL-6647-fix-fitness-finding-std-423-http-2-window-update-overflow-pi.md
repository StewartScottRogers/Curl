---
id: BL-6647
title: Fix fitness finding STD-423: HTTP/2 WINDOW_UPDATE overflow, PING on a stream, or SETTINGS on a stream exit 16; curl exits 92 with its invalid-frame line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd423Tests.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6647 â€” Fix fitness finding STD-423: HTTP/2 WINDOW_UPDATE overflow, PING on a stream, or SETTINGS on a stream exit 16; curl exits 92 with its invalid-frame line

## Goal

STD-423 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 WINDOW_UPDATE overflow, PING on a stream, or SETTINGS on a stream exit 16; curl exits 92 with its invalid-frame line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-423`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the raw-frame mock, after the request, sends (a) `WINDOW_UPDATE` on stream 1 with increment 0x7fffffff, (b) `PING` (8 bytes, not ACK) on stream 1, or (c) `SETTINGS {MAX_CONCURRENT_STREAMS=10}` on stream 1; waits 0.3 s; answers normally.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge http://127.0.0.1:<p>/wuover -o NUL -w "[%{exitcode}]\n"`; likewise `/pingsid`, `/badsettings?kind=sid`.
- **Expected** (curl 8.23.0 and 8.18): (a) `curl: (92) [HTTP2] [1] received invalid frame: FRAME[WINDOW_UPDATE, incr=2147483647], error -524: Flow control error`; (b) `curl: (92) [HTTP2] [1] received invalid frame: FRAME[PING, len=8, ack=0], error -505: Protocol error`; (c) `curl: (92) [HTTP2] [1] received invalid frame: FRAME[SETTINGS, len=6], error -505: Protocol error`.
- **Actual:** (a) `curl: (16) nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR`; (b), (c) `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`.
- **Likely location:** the HTTP/2 frame reader under `Wire/Http2/` and the invalid-frame path `Http2StreamConnection.cs` gained for STD-339; route these three violations there.
- **Acceptance check:** each repro prints the matching curl line and exits 92.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] each repro prints the matching curl line and exits 92.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd423Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 2c58eb4a b2534338 06ae493a efc6e1b7.
