---
id: BL-6620
title: Fix fitness finding STD-421: HTTP/3 accepts malformed response fields and applies chunked decoding to an HTTP/3 body
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd421Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6620 â€” Fix fitness finding STD-421: HTTP/3 accepts malformed response fields and applies chunked decoding to an HTTP/3 body

## Goal

STD-421 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/3 accepts malformed response fields and applies chunked decoding to an HTTP/3 body. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-421`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silently wrong output) · **Confidence:** Confirmed (2 runs per case, both platforms) · **Area:** HTTP/3 · **Platforms:** Windows, Linux
- **Server:** an aioquic 1.9.3 HTTP/3 mock whose `/hdrs?h=name:value&body=…` adds that field to a `:status 200` response and sends `body` as DATA.
- **Repro:**
  1. `curl -sSk -m 10 --http3-only "https://127.0.0.1:<p>/hdrs?h=transfer-encoding:chunked&body=5%0D%0Ahello%0D%0A0%0D%0A%0D%0A" -w " [%{http_code} %{size_download} %{exitcode}]\n"`
  2. the same with `h=X-Upper:1`, `h=connection:close`, `h=keep-alive:5`, `h=upgrade:foo`, `h=proxy-connection:x`
  3. `/hdrs?nostatus=1` and `/hdrs?status=abc`
- **Expected** (curl 8.23.0): cases 1 and 2 `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_CLOSING`, `[200 0 56]`, no body (RFC 9114 §4.2: connection-specific fields and uppercase names make the message malformed); case 3 `[000 0 56]` with the same text.
- **Actual:** case 1 prints `hello`, `[200 5 0]` (chunked decoding applied to an HTTP/3 body); case 2 exit 0 with the body; case 3 `curl: (95) HTTP/3 stream 0 reset by server (error 0x10e MESSAGE_ERROR)`, though the client sent the reset. The port's HTTP/2 path already rejects all of these with exit 92.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs`, `ReceiveHeaders`: it checks only `:status`; add the field checks of `Http2StreamConnection.InvalidHeaderFieldReceived`, and never select chunked decoding on HTTP/3.
- **Acceptance check:** all cases exit 56 with `[200 0 56]` (case 3: `[000 0 56]`) and no body, on both platforms.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] all cases exit 56 with `[200 0 56]` (case 3: `[000 0 56]`) and no body, on both platforms.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd421Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: Http3StreamConnection.ReceiveHeaders checked only :status, so connection-specific and uppercase fields passed and transfer-encoding: chunked was applied to the body.
Fix: ReceiveHeaders runs Http2ResponseHead.IndexOfInvalidField (heads and trailers) and a missing or non-numeric :status through RejectMalformedFields: writes the status line and fields before the bad one, then fails as BrokenMessageFraming (exit 56, ngtcp2_conn_writev_stream returned error: ERR_CLOSING). Replaces the old client reset, exit 95.
Test: FitnessStd421Tests.cs; updated the no-status test (HttpProtocolHandlerTests.Http3.cs) and the non-numeric content-length test (FitnessStd337Tests.cs), which nghttp3 also rejects as malformed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1df524f2 cd050d6f 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. HTTP/3 malformed fields now fail exit 56
