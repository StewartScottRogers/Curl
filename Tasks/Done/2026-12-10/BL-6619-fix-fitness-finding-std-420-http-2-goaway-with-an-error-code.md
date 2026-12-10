---
id: BL-6619
title: Fix fitness finding STD-420: HTTP/2 GOAWAY with an error code that still covers the stream cuts its body short (exit 18); curl finishes the stream
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd420Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6619 â€” Fix fitness finding STD-420: HTTP/2 GOAWAY with an error code that still covers the stream cuts its body short (exit 18); curl finishes the stream

## Goal

STD-420 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 GOAWAY with an error code that still covers the stream cuts its body short (exit 18); curl finishes the stream. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-420`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (data loss) · **Confidence:** Confirmed (3 runs per platform, h2c and TLS) · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the h2 mock sends `:status 200`, `content-length: 20`; DATA `0123456789` without END_STREAM; `GOAWAY(last_stream_id=1, error=INTERNAL_ERROR)`; DATA `abcdefghij` with END_STREAM; closes.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/goaway?when=data&last=1&code=2" -w " [%{http_code} %{size_download} %{exitcode}]\n"`; also `code=1`, `code=11`.
- **Expected** (curl 8.23.0 and 8.18): `0123456789abcdefghij [200 20 0]`.
- **Actual:** `0123456789` then `curl: (18) Transferred a partial file`, `[200 10 18]`. With `code=0` the port matches.
- **Likely location:** `Http2StreamConnection.cs`, `GoAwayFailure()` ("a GOAWAY with an error: exit 18 once the final head is in (STD-315)"): a stream at or below `last_stream_id` must keep reading until END_STREAM.
- **Acceptance check:** the repro prints all 20 bytes and `[200 20 0]` for codes 1, 2, 11.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints all 20 bytes and `[200 20 0]` for codes 1, 2, 11.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd420Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `Http2Connection.ReceiveGoAway` threw `Http2GoAwayException` for every GOAWAY with an error code, so the stream died even when its last stream ID still covered it. Fix: `IsGoAwayFatal` throws only for a stream above the last stream ID, or for an error GOAWAY when no stream is open or one has no body yet (STD-315, STD-419, CGR-272 unchanged); `Http2Stream.IsDataReceived` marks a stream whose body began. Tests: `FitnessStd420Tests` (Http, codes 1, 2, 11 give 20 bytes, exit 0) and `Std420GoAwayTests` (Http2). Touched Wire/Http2 beyond the listed files because the throw is there.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e634908a 61dc84e9 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. GOAWAY with an error that covers a stream with body no longer cuts it short
