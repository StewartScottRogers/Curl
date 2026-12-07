---
id: BL-6491
title: Fix fitness finding STD-337: HTTP/3 accepts a response body that breaks the response's framing
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd337Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6491 — Fix fitness finding STD-337: HTTP/3 accepts a response body that breaks the response's framing

## Goal

STD-337 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/3 accepts a response body that breaks the response's framing. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-337`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** HTTP/3 · **Flag:** silent wrong operation (response cut to Content-Length and reported as success)
- **Mock (aioquic):** `/cl?n=20&cl=10` sends `content-length: 10` and a 20-byte body; `/cl?n=10&cl=20` the reverse; `/status?s=204` and `/status?s=304` send a 7-byte body.
- **Repro:** `curl-port -sSk --http3-only "https://127.0.0.1:<p>/cl?n=20&cl=10" -o o.bin -w "[%{exitcode} %{http_code} %{size_download}]\n"`, and the same for the other three paths.
- **Expected (curl 8.23.0 in byo-curl):** every case fails with `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_CLOSING`, exit 56.
- **Actual:** `/cl?n=20&cl=10`: `[0 200 10]`. `/cl?n=10&cl=20`: `curl: (18) end of response with 10 bytes missing`. 204 and 304: exit 0. Linux the same.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs` / `Http3Session.cs`: treat DATA beyond Content-Length, a short body at stream end, or any DATA on a 204/304 as H3_MESSAGE_ERROR (RFC 9114 §4.1.2).
- **Acceptance check:** all four cases exit 56, and nothing beyond Content-Length is written.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] all four cases exit 56, and nothing beyond Content-Length is written.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd337Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 3b8fb770 e64e972f 06ae493a efc6e1b7.
