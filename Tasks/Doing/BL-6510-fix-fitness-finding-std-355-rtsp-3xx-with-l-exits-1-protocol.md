---
id: BL-6510
title: Fix fitness finding STD-355: RTSP 3xx with `-L` exits 1 'Protocol 'rtsp' is disabled (in redirect)'; curl exits 0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd355Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6510 — Fix fitness finding STD-355: RTSP 3xx with `-L` exits 1 'Protocol 'rtsp' is disabled (in redirect)'; curl exits 0

## Goal

STD-355 from the outside fitness review of 2026-12-07T0124 no longer reproduces: RTSP 3xx with `-L` exits 1 "Protocol "rtsp" is disabled (in redirect)"; curl exits 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-355`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs on Windows against Git for Windows curl 8.22; curl 8.23.0 in byo-curl agrees) · **Area:** RTSP (System32 curl has RTSP disabled at runtime, so Git curl is the Windows reference)
- **Setup:** a scripted RTSP server answers OPTIONS with `RTSP/1.0 301 Moved\r\nCSeq: 1\r\nLocation: rtsp://127.0.0.1:1/z\r\n\r\n`.
- **Repro:** `curl-port -sS -m 8 -L -i rtsp://127.0.0.1:<p>/x`, then read the exit code.
- **Expected:** the 63-byte 301 response on stdout, nothing on stderr, exit 0, and a single OPTIONS request: curl does not follow Location for RTSP.
- **Actual:** the same 63 bytes, then `curl: (1) Protocol "rtsp" is disabled (in redirect)` on stderr, exit 1.
- **Likely location:** the redirect-follow decision in the HTTP-family response handling that RTSP reuses: RTSP responses should never be treated as redirects.
- **Acceptance check:** exit 0, the same 63 bytes, empty stderr, one OPTIONS in the server log.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] exit 0, the same 63 bytes, empty stderr, one OPTIONS in the server log.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd355Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: e7794e1d 11730589 06ae493a efc6e1b7.
