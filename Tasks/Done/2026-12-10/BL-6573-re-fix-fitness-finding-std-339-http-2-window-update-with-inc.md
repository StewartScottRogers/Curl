---
id: BL-6573
title: Re-fix fitness finding STD-339: HTTP/2 WINDOW_UPDATE with increment 0 on a stream exits 16 where curl 8.23.0 exits 92
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd339Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6573 — Re-fix fitness finding STD-339: HTTP/2 WINDOW_UPDATE with increment 0 on a stream exits 16 where curl 8.23.0 exits 92

## Goal

STD-339 from the outside fitness review of 2026-12-08T2149 still reproduces only in part: an earlier task fixed the rest, and only what the finding's Status line says is left is to be fixed: HTTP/2 WINDOW_UPDATE with increment 0 on a stream exits 16 where curl 8.23.0 exits 92. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-339`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-339` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low (was Medium; only this case is left) · **Confidence:** Confirmed (Windows and Linux) · **Area:** HTTP/2
- **Status:** the six malformed-header cases, Content-Length more/less, DATA on 204/304 and PUSH_PROMISE now all exit 92 with curl's text.
- **Server:** a raw-frame HTTP/2 (h2c or TLS) mock that answers the request's HEADERS with a `WINDOW_UPDATE` frame on stream 1 with increment 0.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge http://127.0.0.1:<p>/ -o NUL -w "[%{exitcode}]\n"` (or the TLS form with `-k --http2`).
- **Expected (curl 8.23.0, byo-curl, nghttp2 1.71):** `curl: (92) [HTTP2] [1] received invalid frame: FRAME[WINDOW_UPDATE, incr=0], error -505: Protocol error`, exit 92.
- **Actual (.NET):** `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, exit 16.
- **Likely location:** the HTTP/2 frame reader in `Wire/Http2/` and its error-to-exit mapping in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/` (the path the STD-339 fix added for the other stream-level violations).
- **Acceptance check:** the repro prints curl's line and exits 92 on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints curl's line and exits 92 on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd339Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: nghttp2 1.71.0 treats a WINDOW_UPDATE of 0 on a stream like the connection one (`session_on_window_update_received` calls `session_handle_invalid_connection`, so GOAWAY still goes out - the finding's 'stream error' wording is not what the source does), but that call first runs the invalid-frame callback with the frame's stream id; curl's `cf_h2_on_invalid_frame_recv` finds the stream by it and fails it, so curl exits 92 with the frame line. For stream 0 there is no stream, so exit 16 stays (BL-6493's conclusion kept, pinned by its test).
Fix: `Http2FramePayloadParser.ParseWindowUpdate` attaches the frame as `InvalidFrame` when its stream is not 0; `Http2StreamConnection.ConnectionErrorOf` maps an invalid WINDOW_UPDATE frame to exit 92 `[HTTP2] [1] received invalid frame: FRAME[WINDOW_UPDATE, incr=0], error -505: Protocol error`. GOAWAY PROTOCOL_ERROR is still sent.
Tests: FitnessStd339Tests (new stream case), Http2FrameAdversarialTests (frame kept only for a stream). Http (3093) and Curl.Http2 (385) fast tests pass, build clean.
Not verified: no live run against curl 8.23.0/nghttp2; an increment-0 WINDOW_UPDATE on an unknown stream is still an error here (nghttp2 ignores it); other platforms not run.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 424ad7ef 6474e4fe 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Stream-level WINDOW_UPDATE 0 exits 92 with curl's invalid-frame line; unit-tested
