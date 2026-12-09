---
id: BL-6571
title: Fix fitness finding STD-384: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd384Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6571 — Fix fitness finding STD-384: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95)

## Goal

STD-384 from the outside fitness review of 2026-12-08T2149 no longer reproduces: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-384`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (exit is non-zero either way, but received data is lost) · **Confidence:** Confirmed (Windows 4 runs, Linux 1; the delayed-reset control matches curl) · **Area:** HTTP/3
- **Server (aioquic 1.9.3 HTTP/3 mock):** `/reset?n=N&code=C` sends `:status 200` and `content-length: 2N`, then N body bytes, then `quic.reset_stream(sid, C)` in the same flush. With `&delay=1` the reset is sent 1 s later.
- **Repro:** `curl -sSk --http3-only -m 10 "https://127.0.0.1:<p>/reset?n=1000&code=0x10c" -o out.bin -w "[%{exitcode} %{http_code} %{size_download}]\n"`; also `code=0x102`, `code=0x100`, `n=100000`.
- **Expected (curl 8.23.0, byo-curl):** `curl: (18) HTTP/3 stream 0 reset by server (error 0x10c REQUEST_CANCELLED)`, `[18 200 1000]`, `out.bin` holds 1000 bytes. `code=0x100`: `curl: (18) end of response with 1000 bytes missing`, `[18 200 1000]`. `n=100000&code=0x102`: `[18 200 4606]`.
- **Actual (.NET, Windows and Linux):** `curl: (95) HTTP/3 stream 0 reset by server (error 0x10c REQUEST_CANCELLED)`, `[95 000 0]`, no `out.bin`, and `-D -` prints no headers. `code=0x100`: `curl: (95) HTTP/3 stream 0 was closed cleanly, but before getting all response header fields, treated as error`. `code=0x10b`: exit 56 matches but `size_download` is 0 (curl: 1000). With `&delay=1` the port matches curl exactly (`[18 200 1000]`): stream data that is buffered but not yet read is dropped when RESET_STREAM is processed (the fixed STD-338 pattern, now for RESET_STREAM).
- **Likely location:** RESET_STREAM handling in `Wire/Quic/Curl.Quic.UnitLibrary` (`QuicStream` / `QuicConnection`, where the stream's receive buffer is discarded) and `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs`: hand over the HEADERS and DATA already received before raising the reset.
- **Acceptance check:** without a delay, `/reset?n=1000&code=0x10c` prints curl's message and `[18 200 1000]` and `out.bin` holds 1000 bytes, on Windows and Linux; `code=0x100` exits 18 with `end of response with 1000 bytes missing`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] without a delay, `/reset?n=1000&code=0x10c` prints curl's message and `[18 200 1000]` and `out.bin` holds 1000 bytes, on Windows and Linux; `code=0x100` exits 18 with `end of response with 1000 bytes missing`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd384Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
