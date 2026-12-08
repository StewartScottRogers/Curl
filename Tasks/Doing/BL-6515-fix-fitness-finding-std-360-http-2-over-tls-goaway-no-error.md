---
id: BL-6515
title: Fix fitness finding STD-360: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is retried once instead of 5 times
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd360Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6515 — Fix fitness finding STD-360: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is retried once instead of 5 times

## Goal

STD-360 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is retried once instead of 5 times. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-360`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** HTTP/2 over TLS
- **Mock:** answers each request with GOAWAY (NO_ERROR, last_stream_id 0), then closes without close_notify.
- **Repro:** `curl-port -sSk --http2 https://127.0.0.1:<p>/goaway0`
- **Expected (curl 8.23.0 in byo-curl):** 6 requests reach the server, then `curl: (56) Connection died, tried 5 times before giving up`. Over h2c the port already matches this.
- **Actual:** 2 requests, then `curl: (56) schannel: server closed abruptly (missing close_notify)`.
- **Likely location:** the retry decision in `Http2Session` / connection reuse, which treats the TLS EOF after GOAWAY as fatal instead of as a refused request.
- **Acceptance check:** 6 requests are logged and the message matches.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] 6 requests are logged and the message matches.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd360Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 35f26b35 561970ef 06ae493a efc6e1b7.
