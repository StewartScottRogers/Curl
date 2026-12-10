---
id: BL-6658
title: Re-fix fitness finding STD-383: Expect: 100-continue with a 102 reply: -v prints the 102 after the wait and upload lines; curl prints it when it arrives
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd383Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6658 â€” Re-fix fitness finding STD-383: Expect: 100-continue with a 102 reply: -v prints the 102 after the wait and upload lines; curl prints it when it arrives

## Goal

STD-383 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: Expect: 100-continue with a 102 reply: -v prints the 102 after the wait and upload lines; curl prints it when it arrives. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-383`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-383` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP Expect · **Platforms:** Windows
- **Fixed part:** a 417 to a user-supplied `Expect` is retried (`[417 47]` matches); the 102 no longer ends the wait early (about 1 s, `Done waiting for 100-continue`).
- **Mock:** on a request with `Expect`, sends `HTTP/1.1 102 Processing\r\n\r\n`, then reads the body and answers 200.
- **Repro:** `curl -v -sS -d @small.txt -H "Expect: 100-continue" http://127.0.0.1:P/102 -o out` (`small.txt` = 11 bytes)
- **Expected** (System32, byo-curl 8.23.0): `< HTTP/1.1 102 Processing`, `<`, `* Done waiting for 100-continue`, `* upload completely sent off: 11 bytes`, `< HTTP/1.1 200 OK`.
- **Actual:** `* Done waiting…`, `* upload completely sent off…`, then `< HTTP/1.1 102 Processing`, `< HTTP/1.1 200 OK`.
- **Likely location:** `HttpContinueWaitConnection.cs` (Original/Protocols/Http): report the interim head as soon as it is read during the wait.
- **Acceptance check:** the `-v` order of the repro matches curl's.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the `-v` order of the repro matches curl's.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd383Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the wait skipped a 102 but left it in the replay buffer, so the head reader printed it only after the wait and upload lines. Fix: HttpContinueWaitConnection.InterimHeadArrived (set by SendBodyAsync to HttpResponseHeadReader.ReadInterimHeadAsync) reads and reports each skipped interim head as soon as it arrives, served from the buffered bytes only. Test: FitnessStd383Tests (-v order end to end, and the hook). Not measured against real curl in this run (order taken from the finding's expected output); Http.UnitTests green (3155).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 09420fcd 8abecc85 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. 102 reported as it arrives during the Expect wait
