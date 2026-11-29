---
id: BL-6122
title: Create the --alt-svc file when -Z abandons a -T transfer or --interface is refused, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerSetupFailureCleanupFileTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6122 — Create the --alt-svc file when -Z abandons a -T transfer or --interface is refused, as curl does

## Goal

With `--alt-svc as.txt` and an `http` URL, `as.txt` is created, as curl creates it, when `-Z` abandons a batch for a `-T` file that cannot be opened and when `--interface` or `--ech` is refused.

## Context

Found during BL-6109 (ADR-1481). Measured 2026-11-28 on Windows with
`-q -sS -c jar.txt --hsts hs.txt --alt-svc as.txt` against `http://127.0.0.1:1/a`: for `-Z -T nofile.txt`
and `--interface if!`, curl 8.21.0 creates `hs.txt` and `as.txt`; Curl creates only `hs.txt`, because it
never opens the transfer's alt-svc cache on those paths (`CurlCommandRunner.ReportSkippedAsync` and the
setopt refusal in `TransferAfterSetupAsync`). Serial `-T nofile.txt` already matches. Measure `--ech`
and an existing `as.txt` with entries before pinning.

## Acceptance criteria

- [ ] `curl -sS --alt-svc as.txt -Z -T nofile.txt http://127.0.0.1:1/a` and `curl -sS --alt-svc as.txt --interface "if!" http://127.0.0.1:1/a` leave `as.txt` as curl leaves it, each pinned by a unit test.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: ca925057 3d836d5e.
