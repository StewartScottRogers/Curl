---
id: BL-7368
title: Give the upstream cases that are judged by real time a turn with no other test running
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests, Conformance/Harness/Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7368 — Give the upstream cases that are judged by real time a turn with no other test running

## Goal

A conformance case whose postcheck or exit code depends on real time is not judged while the other cases of its assembly run beside it, and a failed 1792 postcheck says the seconds it measured.

## Context

CI run 51715306773 (6ad44c73d6, windows-latest, attempt 2) failed "test1792 [ftps]: FTPS data connection connect timeout includes the 150 wait [26 s]" with "postcheck FAILED: exit code 1" on both attempts. The pool sample at 12.4 s showed 8 pool threads, 43 work items pending and 49.6 s of processor time on 4 processors. The postcheck fails at 2.8 s where --connect-timeout is 2 s. The cause is read, not proved. See BL-7213 for earlier failures of the case.

## Acceptance criteria

- [x] The cases judged by real time run with no other test of the assembly running; upstream's 2.8 s limit and the passing list are unchanged.
- [x] A failed 1792 postcheck names time_total, time_appconnect, their difference and the limit.
- [x] The case is run under full processor load before and after, with counts.

## Notes

- 2026-12-25, session lane 7. How the cases ran: one data-driven method under `[assembly: Parallelize(Workers = 0, Scope = MethodLevel)]`, so rows ran side by side, one worker per processor. Thirteen rows judged by real time (29, 190, 303, 1086, 1112, 1208, 1209, 1696, 1792, 2101, 3017, 5029, 5032) are now rows of a second `[DoNotParallelize]` method, which MSTest runs after the parallel ones. It isolates them from this assembly only: under a solution-wide `dotnet test` other test assemblies still run beside them.
- Not reproduced: no run made the postcheck fail. My processes pinned to 4 processors with 8 busy processes (load at most 55 s a run), ftp and ftps cases (279): old code 8 runs and, with the timed set emptied, 6 more, 0 postcheck failures; 32 busy processes on 32 processors, 6 runs, 0.
- Measured `time_total - time_appconnect` of 1792: beside others under load 2.004 to 2.047 s (6 runs); in its own turn 2.005 to 2.059 s (16 runs; the 55 s load had ended or nearly so by its turn in many of them, appconnect 18 to 108 ms). So the fix is reasoned from the CI pool sample, not proved by a local failure. The next CI failure prints the seconds. No lateness of Curl seen.
- One 1792 first attempt measured 0.002 s and was retried and passed; its failure text was not captured. In the loaded runs of the 13 timed rows alone, two first attempts failed and passed on retry: 303 (`<verify><protocol> differs at byte 0 (line 1): expected "GET /want/303 HTTP/1.1", got the end`) and one other row (`the --output file against <reply><data> differs at byte 26 (line 2): expected "Date: Tue, 09 Nov 2010 14:49:00 GMT", got the end`), both under deliberate load.
- Conformance.UnitTests 4716 passed, 1 skipped, 0 failed; gate Curl.Conformance.UnitLibrary 0 failing members. `dotnet format --verify-no-changes` reports FINALNEWLINE in `UpstreamMissingSourceFileSkipTests.cs` and `UpstreamSourceFileMissingException.cs`, both unchanged here. No ADR.
- Commit 58a95bb974.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 497780d5 16fd89b2 ec34c0f6.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
