---
id: BL-6382
title: Fix fitness finding EXT-146: `--cache-dir` keeps serving a stored GET after a POST, PUT or DELETE to the same URL
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/HttpCacheUnsafeMethodInvalidationTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6382 — Fix fitness finding EXT-146: `--cache-dir` keeps serving a stored GET after a POST, PUT or DELETE to the same URL

## Goal

EXT-146 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--cache-dir` keeps serving a stored GET after a POST, PUT or DELETE to the same URL. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-146`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** extension option `--cache-dir`
- **Mock:** a Python HTTP server on `127.0.0.1:39870` that answers every method with 200, `Cache-Control: max-age=60` and the body `n=<request counter> m=<method>`.
- **Repro:**
  ```
  curl -s --cache-dir cdw http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw -X PUT -d new http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw -X DELETE http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw http://127.0.0.1:39870/p2
  ```
- **Expected (the option's help names RFC 9111):** RFC 9111 §4.4: a cache must invalidate the target URI after an unsafe method receives a non-error status, so the last GET goes to the server.
- **Actual (.NET):** the last GET prints the first response again (`n=16 … m=GET`), the server logs no GET, exit 0. `-d x` (POST) behaves the same.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs` and `CacheableRequest.cs`: only plain GET transfers are hooked, so unsafe methods never remove the `CacheKey` entry (nor the `Location` / `Content-Location` entries).
- **Acceptance check:** the server logs a fourth request `GET /p2` and the last command prints a new `n=` value.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the server logs a fourth request `GET /p2` and the last command prints a new `n=` value.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests/HttpCacheUnsafeMethodInvalidationTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
