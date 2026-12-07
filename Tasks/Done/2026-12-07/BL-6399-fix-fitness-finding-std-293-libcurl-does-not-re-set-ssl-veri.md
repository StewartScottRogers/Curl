---
id: BL-6399
title: Fix fitness finding STD-293: `--libcurl` does not re-set SSL verification for later `--next` handles
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs, CommandLine/Cli/Curl.Cli.UnitTests/LibcurlSslVerificationAfterResetTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6399 — Fix fitness finding STD-293: `--libcurl` does not re-set SSL verification for later `--next` handles

## Goal

STD-293 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--libcurl` does not re-set SSL verification for later `--next` handles. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-293`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `--libcurl`
- **Repro:** `curl -sS -o NUL --libcurl lc.c http://127.0.0.1:P/get --next -o NUL http://127.0.0.1:P/get --next -o NUL http://127.0.0.1:P/get; grep -c "SSL_VERIFYPEER, 1L" lc.c` (also with `-H "X: 1"` or `-d x` in a later group).
- **Expected (REF1 8.23.0):** after every `curl_easy_reset(curl);` the code sets `CURLOPT_SSL_VERIFYPEER, 1L` and `CURLOPT_SSL_VERIFYHOST, 1L`: the count is 2.
- **Actual (.NET):** 0; the lines are emitted only when an earlier group used `-k`.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs` lines 187–188: the condition `options.Insecure || verificationRelaxedEarlier` must also hold for every handle after the first.
- **Acceptance check:** the repro's `grep -c` prints 2.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro's `grep -c` prints 2.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/LibcurlSslVerificationAfterResetTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-05 with curl 8.23.0 (Schannel): `--libcurl lc.c URL --next URL --next URL` writes no SSL_VERIFYPEER/HOST for the first handle and `1L` for both after each `curl_easy_reset` (count 2), http or https. Curl now: same (count 2); the `-k` handle writes `0L`. The earlier `verificationRelaxedEarlier` rule is replaced by 'every handle after the first'.

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 3dfdbdde ce11dc8f 06ae493a 1e5edaba efc6e1b7.
- 2026-12-05: Doing -> Done. libcurl source writes SSL_VERIFYPEER/HOST after every curl_easy_reset, matching curl 8.23.0
