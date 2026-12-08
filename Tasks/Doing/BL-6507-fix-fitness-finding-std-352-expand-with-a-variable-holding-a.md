---
id: BL-6507
title: Fix fitness finding STD-352: `--expand-*` with a variable holding a NUL byte says 'null byte'; curl 8.23.0 says 'NUL byte'
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/VariableExpansion.cs, CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd352Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6507 — Fix fitness finding STD-352: `--expand-*` with a variable holding a NUL byte says 'null byte'; curl 8.23.0 says 'NUL byte'

## Goal

STD-352 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--expand-*` with a variable holding a NUL byte says "null byte"; curl 8.23.0 says "NUL byte". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-352`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** command line, error text
- **Repro:** `nul.bin` holds the three bytes `a\0b`; `curl-port -sS --variable "x@nul.bin" --expand-header "X-N: {{x}}" http://127.0.0.1:<p>/`
- **Expected (System32 curl 8.23.0):** first stderr line `curl: variable contains NUL byte`, exit 2.
- **Actual:** `curl: variable contains null byte`, exit 2.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/VariableExpansion.cs`, line 141.
- **Acceptance check:** the first stderr line is `curl: variable contains NUL byte`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the first stderr line is `curl: variable contains NUL byte`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd352Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 25e1755f e7123ebf 06ae493a efc6e1b7.
