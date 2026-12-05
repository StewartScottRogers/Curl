---
id: BL-6401
title: Fix fitness finding STD-295: under `-Z`, a `--retry` wait holds back the other parallel transfers
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.Retry.cs, Hosts/Curl/Curl.Console.UnitTests/ParallelRetryWaitDoesNotBlockOthersTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6401 — Fix fitness finding STD-295: under `-Z`, a `--retry` wait holds back the other parallel transfers

## Goal

STD-295 from the outside fitness review of 2026-12-04T2128 no longer reproduces: under `-Z`, a `--retry` wait holds back the other parallel transfers. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-295`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-Z` with `--retry`
- **Repro:** `curl -sS -Z --retry 1 --retry-delay 2 -o NUL -w "%{http_code}-%{num_retries} " http://127.0.0.1:P/status/503 -o NUL http://127.0.0.1:P/delay/1 -o NUL http://127.0.0.1:P/get` (go-httpbin)
- **Expected (REF1 8.23.0):** `200-0 200-0 503-1` in about 2.1 s (other transfers finish during the retry wait).
- **Actual (.NET):** `503-1 200-0 200-0` in about 3.1 s; `/delay/1` starts only after the 2-second retry wait.
- **Likely location:** the retry wait in `Hosts/Curl/Curl.Console/CurlCommandRunner.Retry.cs` and the parallel scheduler: the wait must not block other transfers.
- **Acceptance check:** the repro prints `200-0 200-0 503-1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro prints `200-0 200-0 503-1`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/ParallelRetryWaitDoesNotBlockOthersTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
