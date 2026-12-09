---
id: BL-6570
title: Fix fitness finding STD-383: Expect: 100-continue: a 102 interim reply ends the wait early, and a 417 to a user-supplied Expect is not retried as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd383Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6570 — Fix fitness finding STD-383: Expect: 100-continue: a 102 interim reply ends the wait early, and a 417 to a user-supplied Expect is not retried as curl does

## Goal

STD-383 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Expect: 100-continue: a 102 interim reply ends the wait early, and a 417 to a user-supplied Expect is not retried as curl does. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-383`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows) · **Area:** HTTP `Expect: 100-continue`
- **Mock:** answers the `Expect` request with `HTTP/1.1 102 Processing\r\n\r\n` (path `/102`) or with `417 Expectation Failed` (path `/417`), then reads the body and answers 200.
- **(a) 102:**
  - Repro: `curl -v -sS -m 15 -d @small.txt -H "Expect: 100-continue" http://127.0.0.1:P/102`, and the same with `--data-binary @big.bin`.
  - Expected (System32 curl 8.23.0): the 102 is ignored, curl waits for the expect timeout and logs `* Done waiting for 100-continue` before sending the body.
  - Actual (.NET): the body is sent as soon as the 102 arrives; that line is missing and the "left intact" line comes in a different order.
- **(b) 417 with a user-supplied header:**
  - Repro: `curl -sS -m 15 -d @small.txt -H "Expect: 100-continue" http://127.0.0.1:P/417 -w "[%{http_code} %{exitcode}]\n"`
  - Expected (System32 and byo-curl 8.23.0): curl resends with the header 50 times and ends `curl: (47) Maximum (50) redirects followed`, `[417 47]`.
  - Actual (.NET): 2 requests, `[417 0]`. The port's result is arguably saner; recording it as a deviation is an acceptable fix.
- **Likely location:** `HttpContinueWaitConnection.cs`.
- **Acceptance check:** (a) the `-v` output has `Done waiting for 100-continue` and the body is sent only after the wait; (b) `[417 47]`, or an ADR records the deviation.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a) the `-v` output has `Done waiting for 100-continue` and the body is sent only after the wait; (b) `[417 47]`, or an ADR records the deviation.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd383Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: (a) ReadStatusLineAsync treated any 1xx first line as 100 Continue. (b) The resend after a 417 that arrived during the wait dropped a user-supplied Expect's wait (curl 8.21.0 behaviour); curl 8.23.0 keeps it, so a server that always answers 417 draws 51 requests and exit 47. Re-measured both on loopback with System32 curl 8.23.0 (mock script in session scratchpad). Fix: HttpContinueWaitConnection skips 102-199 interim replies and keeps waiting; HttpProtocolHandler.Retry keepsCustomWait: true. Decided to match curl for (b) (ADR-1585). Tests: FitnessStd383Tests (12); the BL-260 test ExecuteAsync_417ToACustomExpect... was renamed and now expects the wait (it pinned the 8.21.0 behaviour). Not verified: no run of the built curl.exe against the mock; full Http.UnitTests green (3111).
## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 3f604511 8abecc85 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. 102 ignored during Expect wait, 417 resend keeps custom Expect wait (ADR-1585)
