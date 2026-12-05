---
id: BL-6379
title: Fix fitness finding EXT-147: `--cache-dir` serves a response fetched with one user's `-u` credentials to a request with other, wrong or no credentials
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheKey.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/HttpCacheCredentialBoundaryTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6379 — Fix fitness finding EXT-147: `--cache-dir` serves a response fetched with one user's `-u` credentials to a request with other, wrong or no credentials

## Goal

EXT-147 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--cache-dir` serves a response fetched with one user's `-u` credentials to a request with other, wrong or no credentials. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-147`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (credential boundary: another identity's authenticated response is served without the origin checking the credentials) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** extension option `--cache-dir`
- **Mock:** a Python HTTP server on `127.0.0.1:39870` that answers every method with 200, `Cache-Control: max-age=60` and the body `n=<request counter> auth=<Authorization header received>`.
- **Repro:**
  ```
  curl -s --cache-dir cdw -u alice:pa http://127.0.0.1:39870/a2 -w "[%{http_code} %{exitcode}]\n"
  curl -s --cache-dir cdw -u bob:WRONG http://127.0.0.1:39870/a2 -w "[%{http_code} %{exitcode}]\n"
  curl -s --cache-dir cdw http://127.0.0.1:39870/a2
  ```
- **Expected:** a request with different or wrong credentials does not get another identity's authenticated response without revalidation: key stored entries on the credential, or do not reuse an entry stored for a request with `Authorization` for a request whose `Authorization` differs (RFC 9111 §3.5 intent). `ResponseStorability` treats the cache as private, but one `--cache-dir` is commonly shared by scripts using different accounts.
- **Actual (.NET):** bob with a wrong password gets `n=15 auth=Basic YWxpY2U6cGE=` (alice's response), `[200 0]`; the unauthenticated request gets the same; the server sees only alice's request.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheKey.cs` (key = method + URI only), `ResponseStorability.cs` (`isSharedCache: false`), `HttpCacheTransferHook.IsFreshFor`.
- **Acceptance check:** the second and third commands reach the server (it logs `Auth=Basic Ym9iOldST05H`, then `Auth=None`), and bob gets the server's answer, not alice's.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the second and third commands reach the server (it logs `Auth=Basic Ym9iOldST05H`, then `Auth=None`), and bob gets the server's answer, not alice's.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/HttpCacheCredentialBoundaryTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: a53354c7 93927be8 06ae493a 1e5edaba efc6e1b7.
- 2026-12-04: Decided by Claude under Stewart's delegation: ADR-1541 records the keying choice (SHA-256 of the credential material appended to the URI key; none for requests without credentials).
- 2026-12-04: Repro against built Curl.Console and a loopback HttpListener mock: -u alice:pa, -u bob:WRONG, no credentials -> the server logged Auth=Basic YWxpY2U6cGE=, Auth=Basic Ym9iOldST05H, Auth=None (three requests, each answered with its own n=); alice again was served from the cache. Cache directory holds three files named by hashes only. --ai-help and the option text need no change.
- 2026-12-04: Doing -> Done. cache-dir reuses a stored response only for a request with the same credentials, keyed on a SHA-256 (ADR-1541)
