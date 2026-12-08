---
id: BL-6487
title: Fix fitness finding STD-333: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Retry.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NtlmNegotiation.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd333Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6487 — Fix fitness finding STD-333: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials

## Goal

STD-333 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--anyauth -T -` (chunked upload from stdin) stops at the 401 and exits 0 without uploading; curl retries with credentials. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-333`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs plus a pipe variant; Linux 2 runs plus a pipe variant) · **Area:** HTTP authentication retry with a chunked upload, both builds · **Flag:** silent wrong operation (upload lost, exit 0)
- **Setup:** the nginx `/auth` server of STD-328 (Basic auth `u:p` in front of go-httpbin) on `127.0.0.1:29081`; `big.bin` is 2,000,000 bytes.
- **Repro:**
  - `curl-port -sS -m 20 -o NUL -u u:p --anyauth -T - -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n" http://127.0.0.1:29081/auth < big.bin`
  - `type big.bin | curl-port …` (Windows) or `cat big.bin | curl-port …` (Linux) with the same arguments.
- **Expected (System32 curl 8.23.0; WSL curl 8.18 the same):** `[200 2 2000253 0]` (piped on Windows: `[200 2 2012380 0]`); nginx logs `"PUT /auth" 200` for user `u`.
- **Actual:** `[401 1 0 0]`. `-v` ends with `* HTTP error before end of send, stop sending`, `* abort upload`, `* shutting down connection #0`; no retry is made.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpContinueWaitConnection.cs` (`StopsSending`) and the authentication-retry decision in `HttpProtocolHandler`: the chunked stdin body is treated as not rewindable, so the `--anyauth` retry is dropped. curl sends nothing of the body before the 401 and so can retry.
- **Acceptance check:** both repros print `[200 2 … 0]` and nginx logs `"PUT /auth" 200` for user `u`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print `[200 2 … 0]` and nginx logs `"PUT /auth" 200` for user `u`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd333Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

**Did BL-6481 already fix this?** No. On `81819348b8`, which includes BL-6481's `984730153c`, Curl still printed `[401 1 0 0]`, with `HTTP error before end of send, stop sending`, `abort upload` and `shutting down connection #0`. BL-6481 changed what happens once a retry has been decided. Here no retry was decided at all.

**Cause.** `MayRetry` (`HttpProtocolHandler.Retry.cs`) refused any 401 or 407 retry of a stream body that cannot seek and does not implement `IUploadRewinder`, such as stdin (ADR-0034). It did so even when the body was still held for `100 Continue` and not one byte had been read. curl 8.23.0 has nothing to rewind in that case, so it retries.

**Fix.** `HttpRequestBodyWriter.StreamReadBegun` tells whether this attempt's writer has begun sending a stream body. `RetryOfAsync` passes `bodyUnread = !upload.StreamReadBegun` to every authentication-retry path that reaches `MayRetry`: Basic and Digest, proxy 407, and the NTLM Type 1 resend. `MayRetry` now allows a retry when no byte of the body has been read. The stream stays unread, and the retry sends it from its start. BL-6481's path then closes the first connection with `close instead of sending unknown amount of more bytes`.

A stdin body that was already read when the 401 came is still not retried, as before (ADR-0034). That happens when the wait ran out or when there was no `Expect`.

**Measured** on Windows with `Record-CurlExchange.ps1 -Connections 2 -RespondAfterBodyBytes 0`. The first connection answered `401` with `WWW-Authenticate: Basic` as soon as the request head arrived; the second answered `200`. Command: `-sS -v -m 20 -o NUL -u u:p --anyauth -T - -w "[%{http_code} %{num_connects} %{size_upload} %{exitcode}]\n"`, with a 2,000,000-byte body sent two ways:
- Piped: the recorder's `-StandardInput`.
- Redirected from a file: a `.cmd` wrapper running `curl.exe %* < big.bin`.

Results, real curl 8.23.0 (`C:\Windows\System32\curl.exe`) against the fixed Curl (`Hosts/Curl/Curl.Console/bin/Debug/net10.0/curl.exe`):
- Both builds printed `[200 2 2000253 0]` in both cases.
- The `-v` output was identical byte for byte, ports aside.
- The recorded request bytes were identical, ports aside: 2,000,546 bytes piped and 2,000,538 redirected. They are the first head with no body, then the authorized PUT carrying `Authorization: Basic dTpw` and the whole chunked body.
- Before the fix, the piped run printed the finding's `[401 1 0 0]`.

The loopback check stands in for the nginx criterion: the authorized PUT got its 200 and its full body. I did not run nginx or Docker, and I made no live Linux run. The handler has no platform branch, and `FitnessStd333Tests` is platform-neutral and uses no sockets.

**Tests.** `FitnessStd333Tests` holds two tests:
- An unread stdin-like upload (`UnrewindableStream`, 2,000,000 bytes) that draws a 401 during the Continue wait. It is retried on a second connection with credentials, no body byte reaches the first connection, the upload size is 2000253, and the close line is written.
- A stdin upload already read before the 401 (`Expect:` suppressed). The 401 is the result: one connection, no retry.

**Build and tests (Windows).**
- `dotnet build Curl.slnx -warnaserror`: clean.
- `dotnet format --verify-no-changes` on the changed files: clean.
- Fast tests (`TestCategory!=Integration`), one project at a time:
  - `Curl.Original.Protocol.Http.UnitTests`: 3046 passed.
  - `Curl.Conformance.UnitTests` (upstream cases): 4531 passed.
  - `Curl.Console.UnitTests`: 3692 passed.
  - `Libcurl.UnitTests`: 1592 passed.
  - `Curl.Api.UnitTests`: 1041 passed.
  - 0 failed in any of them.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 45327eac bd435fe7 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. An --anyauth retry of a stdin upload still held for 100 Continue now goes ahead, matching curl 8.23.0 (STD-333).
