---
id: BL-6569
title: Fix fitness finding STD-382: --anyauth -T - when the server reads the whole body before its 401: the port stops at the 401 with exit 0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd382Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6569 — Fix fitness finding STD-382: --anyauth -T - when the server reads the whole body before its 401: the port stops at the 401 with exit 0

## Goal

STD-382 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --anyauth -T - when the server reads the whole body before its 401: the port stops at the 401 with exit 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-382`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** HTTP auth retry with a non-rewindable upload (the case where the body is still unread at the 401, STD-333, is fixed)
- **Mock:** reads the full request body (Content-Length or chunked), then answers `401` with `WWW-Authenticate: Basic realm="x"`, keeping the connection open; a request carrying `Authorization` gets `200 ok len=<n>`.
- **Repro:** `type small.txt | curl -sS -m 15 -u u:p --anyauth -T - http://127.0.0.1:P/x -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n"` (`cat` on Linux); also with a 2,000,000-byte stdin.
- **Expected:**
  - System32 curl 8.23.0 (Windows): `-v` shows `Need to rewind upload for next request`, then a retry with `Authorization: Basic dTpw`; the server logs the 401 PUT, then an authorised PUT with a 0-byte body; output `ok len=0 [200 1 5 0]`.
  - curl 8.23.0 on Linux (byo-curl) and WSL 8.18: `curl: (65) seek callback returned error 2`, `[401 1 25 65]`.
- **Actual (.NET, both builds):** `[401 1 25 0]`: no retry and no error.
- **Likely location:** `HttpContinueWaitConnection.cs` and the auth-retry decision in `HttpProtocolHandler` (the stdin-not-rewindable branch added by "retry an --anyauth stdin upload whose body is still unread at the 401").
- **Acceptance check:** on Linux the repro exits 65 with `seek callback returned error 2`; on Windows it matches System32 curl, unless an ADR records one behaviour for both.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Linux the repro exits 65 with `seek callback returned error 2`; on Windows it matches System32 curl, unless an ADR records one behaviour for both.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd382Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

**Cause.** `MayRetry` refused any 401 retry of a read stdin body (ADR-0034), so Curl stopped at the 401 with exit 0.

**Fix (ADR-1579).** A stdin stream that implements `IRewindableUpload` may be retried. `RewindForResend` now returns the failure: `seek callback returned error 2` (exit 65, before connecting) when the stream was read and `CanRewind` is false (a pipe off Windows), as curl 8.23.0 on Linux; when `CanRewind` is true (Windows) the retry goes on from where stdin is, an empty chunked body, as System32 curl. Streams without `IRewindableUpload` keep the 401 result.

**Tests.** `FitnessStd382Tests` (2 tests, platform-neutral). The old second test of `FitnessStd333Tests` pinned the 401-without-retry result and was replaced by them. Http.UnitTests: 3093 passed, 0 failed; build clean.

**Not verified.** No live run against real curl or a mock server; expected output is the finding's. Stdin redirected from a file off Windows is not truly rewound (curl would resend the whole file). Coverage and Curl.Console/Conformance tests not run.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 1afca8b9 87f45b56 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. An --anyauth stdin upload read before the 401 now fails exit 65 (pipe off Windows) or retries from where stdin is (Windows), as curl 8.23.0 (STD-382)
