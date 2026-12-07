---
id: BL-6492
title: Fix fitness finding STD-338: HTTP/3 connection closed by the server mid-response discards the headers and body already received
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd338Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6492 — Fix fitness finding STD-338: HTTP/3 connection closed by the server mid-response discards the headers and body already received

## Goal

STD-338 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/3 connection closed by the server mid-response discards the headers and body already received. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-338`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** HTTP/3 · **Flag:** loses received data
- **Mock (aioquic):** `/close?n=1000&code=0x102` sends headers (`content-length: 2000`) and 1000 body bytes, then a QUIC CONNECTION_CLOSE with error 0x102. `n=100000` is a larger variant.
- **Repro:** `curl-port -sSk --http3-only "https://127.0.0.1:<p>/close?n=1000&code=0x102" -o o.bin -w "[%{exitcode} %{http_code} %{size_download}]\n"`
- **Expected (curl 8.23.0 in byo-curl):** `[56 200 1000]`; `o.bin` holds the 1000 bytes (4207 bytes for n=100000); stderr `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_DRAINING`.
- **Actual:** Windows `[56 000 0]`, Linux `[56 200 0]`; `o.bin` is empty; stderr `curl: (56) Failure when receiving data from the peer`.
- **Likely location:** `Http3Session.cs` and the `QuicConnection` close handling: deliver stream data (and headers) from the same and earlier packets before failing the stream.
- **Acceptance check:** both builds print `[56 200 1000]` and `o.bin` holds 1000 bytes.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both builds print `[56 200 1000]` and `o.bin` holds 1000 bytes.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd338Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 47332cc6 0c266c41 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. A connection the server closes mid-response now delivers the stream's received bytes first; unit-tested
