---
id: BL-6166
title: Under -Z, set up a transfer past the first batch when curl does, so its --etag-save warning comes before the last running transfer's failure line
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelTransferQueue.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipOrderTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6166 — Under -Z, set up a transfer past the first batch when curl does, so its --etag-save warning comes before the last running transfer's failure line

## Goal

Under `-Z`, the `--etag-save` warning of a transfer past the first batch is written where curl 8.22.0 writes it
among the other transfers' failure lines.

## Context

Measured by BL-6156 (2026-11-29, Windows, once; `/ucrt64/bin/curl.exe` 8.22.0), nothing listening on port 1, with
`-Z --parallel-max 1 U/a U/b U/c --next --etag-save nodir/x U/d`:
- curl's stderr after the progress meter: `curl: (7)` (a), `curl: (7)` (b), `Warning: Failed creating file for
  saving etags: "nodir/x". Skip this transfer`, `curl: (7)` (c). Exit 7.
- Curl's: `curl: (7)` three times, then the warning. Exit 7.

curl sets a transfer up as soon as the one before it starts; Curl sets it up once a slot is free
(`StartInFreeSlotAsync` in `Curl.Console/CurlCommandRunner.ParallelStart.cs`). Measure other `--parallel-max`
values first.

## Acceptance criteria

- [x] The repro's stderr lines come in curl 8.22.0's order (connect times aside), with its exit code.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the order.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured again 2026-11-29 (Windows, `/ucrt64/bin/curl.exe` 8.22.0, refused port 1, once each; `W` = the
  warning, exit 7 each): max 1 `abc|d` `7 7 W 7`; max 1 `abcd|e` `7 7 7 W 7`; max 1 `ab|c` `7 W 7`; max 2
  `abcd|e` `7 7 W 7 7`; max 2 `abcde|f` `7 7 7 W 7 7`; max 3 `abcdef|g` `7 7 7 W 7 7 7`; max 1 `--fail-early`
  `abc|d` two `(7)` lines, no warning. So transfer N+1 is set up when N is added.
- Setting ETag files up before the slot wait was not enough: the built curl still wrote `7 7 7 W`, a refused
  connect ending before the next setup. A transfer just added is now also held until the next is set up, only
  when `--etag-save` is in its group or a later one (ADR-1518).
- Built curl after the change: max 1 cases and `--fail-early` match curl (`abc|d` three runs in three). Above
  max 1 the warning came later than curl's, as transfers already running ended during the setup: BL-6176.
- Touches widened: `ParallelTransferQueue.cs` (the gate; `ParallelRun.cs` was left alone, BL-6167 in Doing
  holds it) and `Curl.Console/CLAUDE.md`. No other task in Doing named either.
- `dotnet build` 0 warnings; fast tests 115 test projects passed, none failed; `Measure-CodeQuality.ps1
  -Library Curl.Console`: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9679cabb 6a7dee18 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z, a transfer past the first batch is set up when curl does, so its --etag-save warning comes before the last running transfer's failure line
