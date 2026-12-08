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
completed:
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

- [ ] stderr equals curl 8.23.0's text for each case.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd359Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: a9123a4f 1ebeb284 06ae493a efc6e1b7.
