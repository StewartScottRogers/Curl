---
id: BL-6628
title: Fix fitness finding STD-396: -v omits the lines curl writes when it refuses an HTTP/0.9 reply
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpStatusLine.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd396Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6628 â€” Fix fitness finding STD-396: -v omits the lines curl writes when it refuses an HTTP/0.9 reply

## Goal

STD-396 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -v omits the lines curl writes when it refuses an HTTP/0.9 reply. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-396`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/1.1 · **Platforms:** Windows, Linux
- **Mock:** answers any request with `HELLOHTTP/1.1 200 OK\r\n\r\n` and closes (the same bytes after a CONNECT 200 with `Content-Length: 5` and body `HELLO` behave the same).
- **Repro:** `curl -v -sS http://127.0.0.1:P/h09`
- **Expected** (System32, byo-curl 8.23.0): `* Received HTTP/0.9 when not allowed`, `< HELLOHTTP/1.1 200 OK`, `* Invalid response header`, then `curl: (1) Received HTTP/0.9 when not allowed`.
- **Actual:** only the final `curl: (1) …` line; the exit code is correct.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpStatusLine.cs` and the head reader (`HttpTransferMessages.Http09NotAllowed`).
- **Acceptance check:** `-v` of the repro shows the three lines before the error.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] `-v` of the repro shows the three lines before the error.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd396Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a first line refused as HTTP/0.9 threw from the status-line parse before anything was reported; only the final error line appeared.
Fix: HttpResponseHeadReader.ParseStatusLineReportingHttp09Refusal reports `* Received HTTP/0.9 when not allowed`, the `< ` line and `* Invalid response header` (new HttpTransferMessages.InvalidResponseHeader) before the throw, for a whole first line not after a 1xx head. Measured with Record-CurlExchange.ps1 (curl 8.22.0 debug build): same order; a first line cut before its newline prints no Invalid response header and is not covered here.
Test: FitnessStd396Tests.cs.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 53913bca c0c096b8 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Report the HTTP/0.9 refusal lines under -v
