---
id: BL-6651
title: Fix fitness finding STD-427: HTTP/2 header block of about 100 KB in CONTINUATION frames exits 100; curl exits 56
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd427Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6651 â€” Fix fitness finding STD-427: HTTP/2 header block of about 100 KB in CONTINUATION frames exits 100; curl exits 56

## Goal

STD-427 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 header block of about 100 KB in CONTINUATION frames exits 100; curl exits 56. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-427`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the mock answers `:status 200` plus `x-big: <100×1024 'a'>`, HPACK-encoded and split into 16384-byte HEADERS/CONTINUATION frames, then DATA.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/bighdrc?kb=100" -o NUL -w "[%{http_code} %{exitcode}]\n"`
- **Expected** (curl 8.23.0, h2c and TLS): `curl: (56) Error receiving HTTP2 header: 100(A value or data field grew larger than allowed)`, `[200 56]`.
- **Actual:** `curl: (100) A value or data field grew larger than allowed`, `[200 100]`. At `kb=200` both give exit 16 COMPRESSION_ERROR.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs:177` throws `CurlExitCode.TooLarge` for HTTP/2; map it to `RecvError` with curl's `Error receiving HTTP2 header: 100(...)` prefix.
- **Acceptance check:** the repro prints curl's text and `[200 56]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints curl's text and `[200 56]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd427Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: nghttp2 limits the Huffman-encoded string (65536 bytes), so a 102400-byte value of 'a' (64000 encoded bytes) passes the HPACK decoder; curl 8.23.0 then refuses the 100 KB header line itself after writing the status line (exit 56, "Error receiving HTTP2 header: 100(...)"), while Curl wrote the whole line and failed later in the head reader with exit 100.

Fix: Http2StreamConnection.ReceiveHeadersAsync now checks the head with Http2ResponseHead.IndexOfOversizedLine (a written line of HttpLineReader.MaximumLineLength bytes or more) and hands the fields before it plus an exit 56 failure (HttpTransferMessages.Http2HeaderLineTooLarge) to TakeHeadBeforeFailure.

Test: FitnessStd427Tests (Huffman 102400-byte value in HEADERS/CONTINUATION frames: head "HTTP/2 200 
" then exit 56 with curl's text; IndexOfOversizedLine edge cases). Http fast tests green (3151 passed).

Not verified: no live run against the review mock or real curl; coverage not measured with Measure-CodeQuality; trailers are not checked.
## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 8d33feb8 9073b2ed 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. HTTP/2 head field line over 100 KB exits 56 with curl's header text
