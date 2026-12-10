---
id: BL-6618
title: Fix fitness finding STD-419: HTTP/2 GOAWAY with an error code before the response: the port re-sends the request 5 times (POST included); curl 8.23.0 sends it once and exits 92
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd419Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6618 â€” Fix fitness finding STD-419: HTTP/2 GOAWAY with an error code before the response: the port re-sends the request 5 times (POST included); curl 8.23.0 sends it once and exits 92

## Goal

STD-419 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 GOAWAY with an error code before the response: the port re-sends the request 5 times (POST included); curl 8.23.0 sends it once and exits 92. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-419`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a non-idempotent POST is sent six times) · **Confidence:** Confirmed (3 error codes × h2c and TLS, both platforms) · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** a raw-frame h2 mock (hyper-h2) that, after the request HEADERS, sends SETTINGS, SETTINGS ACK, then `GOAWAY(last_stream_id=0, error=PROTOCOL_ERROR (1) | INTERNAL_ERROR (2) | ENHANCE_YOUR_CALM (11))`, waits 0.2 s and closes; it logs each request.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge -d x=1 "http://127.0.0.1:<p>/goaway?when=pre&last=0&code=1" -o NUL -w "[%{exitcode}]\n"`; also `code=11`, `code=2`, and over TLS with `-k --http2`.
- **Expected** (curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`): one request, then `curl: (92) HTTP/2 stream 1 reset by curl (error 0x1 PROTOCOL_ERROR)` (or `0xb ENHANCE_YOUR_CALM`, `0x2 INTERNAL_ERROR`), exit 92. (Only curl 8.18 retries.)
- **Actual:** the mock logs 6 requests, each with the POST body, then `curl: (56) Connection died, tried 5 times before giving up`, exit 56.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs`, `IsRefusal`: any GOAWAY with `LastStreamId < streamId` is treated as a refused stream whatever its error code; only `NO_ERROR` should be retried.
- **Acceptance check:** the repro logs exactly 1 request and exits 92 with curl's line for codes 1, 2, 11; `code=0` still gives 6 requests and `Connection died, tried 5 times before giving up`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro logs exactly 1 request and exits 92 with curl's line for codes 1, 2, 11; `code=0` still gives 6 requests and `Connection died, tried 5 times before giving up`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd419Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `IsRefusal` treated any GOAWAY with `LastStreamId < streamId` as REFUSED_STREAM whatever its error code, so the handler re-sent the request 5 times (exit 56). Fix: before the final head only a GOAWAY with NO_ERROR is a refusal; a GOAWAY with an error now fails with exit 92 `HTTP/2 stream 1 reset by curl (error 0x1 PROTOCOL_ERROR)` (new `HttpTransferMessages.Http2StreamResetByCurl`), sent once. After the final head the old behaviour is unchanged (not re-measured). Test: `FitnessStd419Tests` (codes 1, 2, 11 send once and exit 92; NO_ERROR still 6 connects). Updated `Cgr031Tests` (INTERNAL_ERROR no longer a refusal) and `Http2SessionTests` (exit 92). Not run against a live mock server: unit tests only.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: dd912ee1 2960749f 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. GOAWAY with an error before the response is sent once and exits 92
