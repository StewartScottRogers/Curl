---
id: BL-6506
title: Fix fitness finding STD-351: NUL byte in the HTTP status line: `%{http_code}` is 000; curl reports 200
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpLine.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd351Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6506 — Fix fitness finding STD-351: NUL byte in the HTTP status line: `%{http_code}` is 000; curl reports 200

## Goal

STD-351 from the outside fitness review of 2026-12-07T0124 no longer reproduces: NUL byte in the HTTP status line: `%{http_code}` is 000; curl reports 200. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-351`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** write-out, HTTP/1.1
- **Mock:** answers `HTTP/1.1 200 O\x00K\r\nContent-Length: 2\r\n\r\nok`.
- **Repro:** `curl-port -sS -o NUL -w "[%{http_code} %{exitcode}]\n" http://127.0.0.1:<p>/`
- **Expected (System32 curl 8.23.0):** `[200 8]` and `curl: (8) NUL byte in header`.
- **Actual:** `[000 8]` with the same stderr.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpLine.cs` (around line 84) / `HttpResponseHeadBuilder.cs` (around line 237): record the status code before failing on the NUL, as BL-6448 did for the bare-CR case.
- **Acceptance check:** the repro prints `[200 8]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro prints `[200 8]`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd351Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 0720e314 0de4c77e 06ae493a efc6e1b7.
