---
id: BL-6175
title: Report -Z --fail-early aborted transfers in completion order, before a connecting transfer that ends later
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6167]
touches: [Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs, Curl.Console/CLAUDE.md, Curl.Console/CurlCommandRunner.ParallelRunSetup.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6175 — Report -Z --fail-early aborted transfers in completion order, before a connecting transfer that ends later

## Goal

A `-Z --fail-early` run writes its `-w` and `curl: (N)` lines in the same order as curl 8.22.0 when one transfer is aborted before a connecting one ends.

## Context

Found by BL-6167 (measured 2026-11-29, curl 8.22.0 Schannel, Windows; ADR-1517):
`curl -Z --fail-early -s -m 5 -w 'n=%{urlnum} e=%{exitcode}\n' http://127.0.0.1:1/0 http://127.0.0.2:1/1 http://127.0.0.1:<a listener that never replies>/2`
prints n=0 e=7, n=2 e=42, n=1 e=7; Curl prints n=0 e=7, n=1 e=7, n=2 e=42, because aborted reports are deferred
to the end of the run in command-line order (ADR-0127, measured on curl 8.21.0). Measure the order of several
aborted transfers, and of ones that never started, on 8.22.0 before changing it.

## Acceptance criteria

- [x] The command line above gives its `-w` lines in the same order as curl 8.22.0.

- [x] Focused unit tests in `Curl.Console.UnitTests` pin the order, and the fast tests pass.

## Notes

- Measured on curl 8.22.0 (table in ADR-1519): aborted transfers are reported when aborted, in command-line order among
  those aborted together; a connecting one when it ends; the one set up and never added last.
- Fix: `ParallelRun` holds aborted reports until every transfer the abort reaches has ended, and writes them ahead of
  a later own-result report. Reports of never-started and `--skip-existing` transfers stay at the end.
- Added to `touches`: `Curl.Console/CLAUDE.md` and `CurlCommandRunner.ParallelRunSetup.cs`, whose text described the old
  order. No other task in Doing names either.
- Verified: the Goal's command and six more mixes give curl's output with the built `curl.exe`; one of two runs of a
  seventh (first failure at once, before the rest of the batch starts) differs because those are skipped, as before this
  change; filed as BL-6180. Fast tests pass; `Measure-CodeQuality.ps1 -Library Curl.Console`: 100% line and branch,
  0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 95adf788 2ee8109a.
- 2026-11-29: Doing -> Done. -Z --fail-early reports aborted transfers as they are aborted, in command-line order among them, before a connecting one that ends later, as curl 8.22.0 (ADR-1519)
