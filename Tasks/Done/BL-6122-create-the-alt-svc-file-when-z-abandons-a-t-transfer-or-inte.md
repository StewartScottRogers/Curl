---
id: BL-6122
title: Create the --alt-svc file when -Z abandons a -T transfer or --interface is refused, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerSetupFailureCleanupFileTests.cs, Curl.Console/CLAUDE.md, Documentation/Planning/Decisions/ADR-1481-a-transfer-that-fails-at-setup-writes-no-cookie-jar.md]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] `curl -sS --alt-svc as.txt -Z -T nofile.txt http://127.0.0.1:1/a` and `curl -sS --alt-svc as.txt --interface "if!" http://127.0.0.1:1/a` leave `as.txt` as curl leaves it, each pinned by a unit test.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-28 on Windows with curl 8.22.0 (mingw, Schannel), and `-Z -T` and `--interface` again
  with 8.23.0 (Windows, Schannel): `-Z -T nofile.txt`, `--interface if!` (with and without `-Z`) create
  `as.txt`, and rewrite an existing one with its unexpired entries only (comments and expired lines
  dropped). A `file` URL gets none; `-Z -T nofile.txt file:///x http://...` writes none. A `-Z` first
  group's transfer writes it when a later `--next` group's `-F` file fails. `--ech` is refused while
  parsing by both builds (exit 2, nothing written), so Curl's `--ech` setopt refusal follows `--interface`.
- Choice: every transfer of an abandoned `-Z` first batch opens its alt-svc cache
  (`ReportAbandonedInFirstBatchAsync`); a `-Z` transfer never in that batch does not. One that
  `EndedBeforeLibcurlWasSetUp` still writes nothing. Recorded by updating ADR-1481, which named this task.
- Widened `touches` to `Curl.Console/CLAUDE.md` and ADR-1481, which both stated the old behaviour; no task
  in Doing on `origin/work/dark-factory` named either.
- Verified: build clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Console` 100% line and
  branch coverage, 0 failing members. Tests are platform-neutral (`Environment.NewLine`, `file:///x`).

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: ca925057 3d836d5e.
- 2026-11-28: Doing -> Done. The --alt-svc file is now written for abandoned -Z first-batch transfers and refused --interface/--ech, as curl writes it.
