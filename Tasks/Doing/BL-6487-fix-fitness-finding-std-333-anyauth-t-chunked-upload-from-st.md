---
id: BL-6487
title: Fix fitness finding STD-333: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd333Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6487 — Fix fitness finding STD-333: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials

## Goal

STD-333 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-333`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs plus a pipe variant; Linux 2 runs plus a pipe variant) · **Area:** HTTP authentication retry with a chunked upload, both builds · **Flag:** silent wrong operation (upload lost, exit 0)
- **Setup:** the nginx `/auth` server of STD-328 (Basic auth `u:p` in front of go-httpbin) on `127.0.0.1:29081`; `big.bin` is 2,000,000 bytes.
- **Repro:**
  - `curl-port -sS -m 20 -o NUL -u u:p --anyauth -T - -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n" http://127.0.0.1:29081/auth < big.bin`
  - `type big.bin | curl-port …` (Windows) or `cat big.bin | curl-port …` (Linux) with the same arguments.
- **Expected (System32 curl 8.23.0; WSL curl 8.18 the same):** `[200 2 2000253 0]` (piped on Windows: `[200 2 2012380 0]`); nginx logs `"PUT /auth" 200` for user `u`.
- **Actual:** `[401 1 0 0]`. `-v` ends with `* HTTP error before end of send, stop sending`, `* abort upload`, `* shutting down connection #0`; no retry is made.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs` (`StopsSending`) and the authentication-retry decision in `HttpProtocolHandler`: the chunked stdin body is treated as not rewindable, so the `--anyauth` retry is dropped. curl sends nothing of the body before the 401 and so can retry.
- **Acceptance check:** both repros print `[200 2 … 0]` and nginx logs `"PUT /auth" 200` for user `u`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] both repros print `[200 2 … 0]` and nginx logs `"PUT /auth" 200` for user `u`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd333Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 45327eac bd435fe7 06ae493a efc6e1b7.
