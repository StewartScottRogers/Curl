---
id: BL-6648
title: Fix fitness finding STD-424: HTTP/2 HEADERS without :status exits 8; curl 8.23.0 exits 92
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd424Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6648 â€” Fix fitness finding STD-424: HTTP/2 HEADERS without :status exits 8; curl 8.23.0 exits 92

## Goal

STD-424 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 HEADERS without :status exits 8; curl 8.23.0 exits 92. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-424`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the mock answers with a HEADERS frame (END_HEADERS) without `:status`, then DATA.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/hdrs?nostatus=1" -o NUL -w "[%{exitcode}]\n"`
- **Expected** (curl 8.23.0): `curl: (92) [HTTP2] [1] received invalid frame: FRAME[HEADERS, len=0, hend=1, eos=0], error -532: Violation in HTTP messaging rule`.
- **Actual:** the same text with `curl: (8)` and exit 8.
- **Likely location:** the missing-`:status` branch in `Http2StreamConnection.cs`.
- **Acceptance check:** the repro exits 92.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 92.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd424Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: RejectHeadWithoutValidStatusAsync gave exit 8 (WeirdServerReply) for a HEADERS frame with no :status, the curl 8.22.0 answer. Fix: curl 8.23.0 exits 92 with the same invalid-frame line, so it now throws Http2Stream. Test: FitnessStd424Tests; Cgr142Tests updated from exit 8 to 92.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 44e6800d f945ef39 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. HEADERS without :status exits 92 like curl 8.23.0
