---
id: BL-6514
title: Fix fitness finding STD-359: HTTP/2 error message text differs from curl 8.23.0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd359Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6514 — Fix fitness finding STD-359: HTTP/2 error message text differs from curl 8.23.0

## Goal

STD-359 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/2 error message text differs from curl 8.23.0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-359`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2, both builds
- **Mock:** hyper-h2 (h2c prior knowledge): `/rst?n=100&code=2` (RST_STREAM INTERNAL_ERROR after 100 bytes), `/rsthead?code=11`, `/settingsbad` (SETTINGS INITIAL_WINDOW_SIZE = 2^31), and two connection WINDOW_UPDATEs that overflow the window.
- **Repro:** `curl-port -sS --http2-prior-knowledge http://127.0.0.1:<p>/rst?n=100&code=2 -o NUL`, and the same for the other paths.
- **Expected (curl 8.23.0 in byo-curl):** `HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)`; `nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR`; for the SETTINGS case `… error 1: PROTOCOL_ERROR`.
- **Actual:** `HTTP/2 stream 1 was not closed cleanly: INTERNAL_ERROR (err 2)`; `nghttp2 recv error -902: The user callback function failed`. Exit codes match (92 and 16).
- **Likely location:** `HttpTransferMessages.cs`, lines 155–181.
- **Acceptance check:** stderr equals curl 8.23.0's text for each case.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] stderr equals curl 8.23.0's text for each case.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd359Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: Curl worded HTTP/2 errors as curl 8.18.0 did (BL-658, CGR-272). curl 8.23.0's `lib/http2.c` (read at tag curl-8_23_0) prints `HTTP/2 stream %d reset by %s (error 0x%x %s)` for a reset stream, and its `cf_h2_on_invalid_frame_recv` returns 0, so nghttp2 shuts the connection down itself and the last message is `nghttp2 shuts down connection with error N: NAME` instead of `nghttp2 recv error -902`. Its "closed cleanly" text also has one space after `getting`, not two.

Fix: `HttpTransferMessages.Http2StreamNotClosedCleanly` became `Http2StreamResetByServer` (`reset by server (error 0x2 INTERNAL_ERROR)`, lower-case hex); `Http2StreamConnection.ConnectionErrorOf` always uses `Http2ShutsDownConnection` (the -902 constant and `IsCallbackFailure` are gone), with a SETTINGS INITIAL_WINDOW_SIZE above 2^31 - 1 reported as PROTOCOL_ERROR, as the review measured; `Http2StreamClosedBeforeHead` lost its double space. ADR-1560. Tests: new `FitnessStd359Tests` (the four reviewed cases); `Cgr272Tests`, `Cgr141Tests`, `HttpTransferMessagesTests` and a data row set in `HttpProtocolHandlerTests.Http2` updated to the new text.

Measured: Curl's Debug build against a C# h2c prior-knowledge stand-in (RST_STREAM INTERNAL_ERROR after 100 body bytes, RST_STREAM 11 before the head, SETTINGS INITIAL_WINDOW_SIZE 2^31, two connection WINDOW_UPDATEs of 2^31-1): `curl: (92) HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)` `[200 92]`; `curl: (92) HTTP/2 stream 1 reset by server (error 0xb ENHANCE_YOUR_CALM)` `[000 92]`; `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`; `curl: (16) nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR`. Build with -warnaserror clean; Http unit tests 3084 pass; `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` reports 0 failing members; whole-solution fast tests exit 0, no failures.

Not verified: no live curl 8.23.0 with HTTP/2 was available (Windows' System32 curl 8.23.0 has no nghttp2: `--http2-prior-knowledge` is refused; Docker is not running; WSL curl is 8.18.0), so the expected text is the one the finding quotes from 8.23.0 plus the 8.23.0 source, not a fresh capture. The single-space "closed cleanly" fix and the "reset by curl" wording (never produced here) rest on the source alone. Linux not run.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: a9123a4f 1ebeb284 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. HTTP/2 stream resets and connection errors now read as curl 8.23.0's http2.c words them; unit-tested
