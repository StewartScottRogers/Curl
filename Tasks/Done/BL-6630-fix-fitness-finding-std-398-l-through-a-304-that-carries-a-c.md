---
id: BL-6630
title: Fix fitness finding STD-398: -L through a 304 that carries a Content-Length body opens a new connection; curl reuses it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.IgnoredBody.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd398Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6630 â€” Fix fitness finding STD-398: -L through a 304 that carries a Content-Length body opens a new connection; curl reuses it

## Goal

STD-398 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -L through a 304 that carries a Content-Length body opens a new connection; curl reuses it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-398`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/1.1 connection reuse · **Platforms:** Windows, Linux
- **Mock:** `HTTP/1.1 304 R\r\nLocation: /echo\r\nContent-Length: 5\r\n\r\nmoved`, keep-alive; `/echo` answers 200.
- **Repro:** `curl -sS -L -o out -w "[%{num_connects}]\n" "http://127.0.0.1:P/redir?code=304&loc=/echo"`
- **Expected** (System32, byo-curl 8.23.0): `[1]`; `-v` shows `setting size while ignoring`, `Connection #0 … left intact`, then `Reusing existing http: connection`.
- **Actual:** `[2]`; `-v` shows `shutting down connection #0` then a new `Trying`.
- **Likely location:** `HttpConnectionPersistence.KeepsAlive` and `HttpProtocolHandler.IgnoredBody.cs` (Original/Protocols/Http): the 304 body is read as ignored but the connection is then closed.
- **Acceptance check:** the repro prints `[1]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[1]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd398Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HttpResponseBodyReader.CopyAsync treated a 304 as bodiless, so the 5 body bytes read with the head counted as excess (FoundExcess) and the connection was closed. Fix: for a 304 with Location and Content-Length that -L follows (not -I, not --ignore-content-length), HttpProtocolHandler.ReadsDiscarded304Body sets HttpResponseBodyReader.ReadsBodyOfBodilessStatus so the body is read as an ignored one and the connection stays reusable. Test: FitnessStd398Tests.cs (the finding's exit-code-side measurement was not re-recorded: Record-CurlExchange closes each connection, so reuse was taken from the finding).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 2f22e9b9 5d9b2cef 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. 304 with Content-Length body followed by -L is read as ignored; connection reused
