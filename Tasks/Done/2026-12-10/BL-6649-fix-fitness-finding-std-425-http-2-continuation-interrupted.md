---
id: BL-6649
title: Fix fitness finding STD-425: HTTP/2 CONTINUATION interrupted by a DATA frame: %{http_code} is 000; curl reports 200
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd425Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6649 â€” Fix fitness finding STD-425: HTTP/2 CONTINUATION interrupted by a DATA frame: %{http_code} is 000; curl reports 200

## Goal

STD-425 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 CONTINUATION interrupted by a DATA frame: %{http_code} is 000; curl reports 200. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-425`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the mock sends HEADERS (no END_HEADERS) with the first 10 bytes of the `:status 200` block, then DATA `oops`, then CONTINUATION with the rest.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge http://127.0.0.1:<p>/contbad -o NUL -w "[%{http_code} %{exitcode}]\n"`
- **Expected** (curl 8.23.0 and 8.18): `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, `[200 16]`. **Actual:** same message, `[000 16]`.
- **Likely location:** header-block assembly in `Http2StreamConnection.cs`: as in the STD-362 fix, record `:status` from the decoded part before failing.
- **Acceptance check:** the repro prints `[200 16]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[200 16]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd425Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a header block interrupted by another frame threw a bare PROTOCOL_ERROR, so the :status already decoded was lost and %{http_code} was 000. Fix: Http2Connection.ContinueHeaderBlock now attaches the fragments and stream to the exception, as the CONTINUATION-flood path does, so the session hands the decoded head to the stream; exit 16 is unchanged. Test: FitnessStd425Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: ce198bd1 7de6ceaf 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. HTTP/2 header block interrupted by DATA keeps the decoded :status (200 16)
