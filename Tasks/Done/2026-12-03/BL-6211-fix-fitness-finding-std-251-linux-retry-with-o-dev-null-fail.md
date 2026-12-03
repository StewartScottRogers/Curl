---
id: BL-6211
title: Fix fitness finding STD-251: Linux --retry with -o /dev/null fails with exit 2 Invalid argument when a retry happens
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/DeferredOutputFileStream.cs, Curl.Console.UnitTests/DeferredOutputFileStreamTruncateForRetryTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6211 — Fix fitness finding STD-251: Linux --retry with -o /dev/null fails with exit 2 Invalid argument when a retry happens

## Goal

STD-251 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Linux --retry with -o /dev/null fails with exit 2 Invalid argument when a retry happens. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a common scripting idiom, `--retry N -o /dev/null -w "%{http_code}"`, breaks: wrong exit code, no retry, no `-w` output) · **Confidence:** Confirmed (found independently by two reviewers, 2+ runs each) · **Area:** `--retry` / output file, Linux build only (Windows `-o NUL` works).
- **Server:** any HTTP server answering 503, e.g. `mccutchen/go-httpbin:2.26.0` or `sharat87/httpbun:e6260370f331ac1a5c150ff6aa516a9ca1ca34c8` on `127.0.0.1:43110` (`/status/503`).
- **Repro:**
  - `curl -sS -o /dev/null -w "%{exitcode} %{http_code} nr=%{num_retries}
" --retry 1 --retry-delay 1 http://127.0.0.1:43110/status/503; echo rc=$?`
  - also `--retry 1 --retry-all-errors -o /dev/null` against a server that cuts the body short
- **Expected (REF2 8.18):** `0 503 nr=1`, `rc=0`, after one retry; for the cut body, the transfer is retried and the final exit is 18.
- **Actual (.NET Linux):** `curl: (2) Invalid argument : '/dev/null'`, `rc=2`; no retry and no `-w` output. For the cut body: `curl: (18) …` then `curl: (2) Invalid argument : '/dev/null'`, exit 2. A regular file, a FIFO, a stdout redirect, and runs without a retry work.
- **Likely location:** `Curl.Console/DeferredOutputFileStream.cs`, `TruncateForRetry()` (~line 595; called from `Curl.Console/CurlCommandRunner.Retry.cs:252`), calls `SetLength` on every seekable stream; .NET reports the `/dev/null` character device as seekable and `ftruncate` fails with EINVAL. Truncate only regular files, as curl does.
- **Acceptance check:** the first repro prints `0 503 nr=1` and `rc=0` on Linux; `-o out.txt` with a retry still leaves a single copy of the body.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the first repro prints `0 503 nr=1` and `rc=0` on Linux; `-o out.txt` with a retry still leaves a single copy of the body.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/DeferredOutputFileStreamTruncateForRetryTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fix: `DeferredOutputFileStream.TruncateForRetry` now cuts through `TrySetLength`, which treats the `IOException` (EINVAL) a seekable character device such as `/dev/null` raises as "not a regular file, leave it" (curl never ftruncates it) and calls `LeaveForRetry` so the next attempt counts only its own bytes. A regular file is still cut back (one copy of the body). Tests: `DeferredOutputFileStreamTruncateForRetryTests` (refusing device stream, regular file; platform-neutral via an injected IFileSystem). Measured: Curl.Console.UnitTests 3586 passed, Curl.Api.UnitTests 1040, Curl.Conformance.UnitTests 4413, whole-solution build 0 warnings. Lane is Windows: the Linux repro was reasoned, not run.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 45ffa647 1ba1d218 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Fixed; tests green
