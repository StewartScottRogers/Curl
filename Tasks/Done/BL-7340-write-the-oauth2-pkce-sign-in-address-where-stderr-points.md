---
id: BL-7340
title: Write the --oauth2-pkce sign-in address where --stderr points
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/OAuth2, Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7340 — Write the --oauth2-pkce sign-in address where --stderr points

## Goal

The sign-in address of `--oauth2-pkce` goes to the `--stderr` file with everything else curl writes to standard error.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 5. Reported, not measured here: the address is on the real standard error and not in the file, twice of two.

## Acceptance criteria

- [x] With `--stderr <file>` the address is in the file, and with `--stderr -` on standard output; without the option nothing changes.
- [x] Other extensions that write to standard error are checked for the same fault, and Notes lists them.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [x] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 2), commit `fix(console): BL-7340 ...`; no ADR (ADR-1635 already says hooks write the run's standard error).
- Cause: `CurlComposition` lent the hooks a writer over the process's standard error, made before `--stderr` is read. `HookStandardError` now lends one that follows the runner's standard error at each write; `StandardErrorLogTarget`, which did that for the log, is renamed `CurrentStandardErrorWriter`. The OAuth2 library is unchanged.
- Extensions writing through `TransferHookServices.StandardError`, all fixed by this: OAuth2 (`--oauth2-pkce` address, `--oauth2-device` user code) and GraphQL (error listing). A child process an extension starts (`mcp` stdio servers, `McpServerProcessStarter`) inherits the process's real standard error and is not covered; filed as a task.
- The two new redirect tests failed before the fix. After: Curl.Console.UnitTests 4016 passed, 43 skipped; Conformance.UnitTests 4713 passed, 1 skipped; Curl.Console 0 failing members.
- Built Curl with `--oauth2-pkce`, its redirect answered with `access_denied` (exit 67), after the last code change: the address is in the `--stderr` file, on standard output with `--stderr -`, and on standard error without the option, on Windows and Linux (WSL Ubuntu).

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 9248b67a e9604a92 342a5f31 24bacccb c271975f.
- 2026-12-24: Doing -> Done. CI run 51673043483 passed
