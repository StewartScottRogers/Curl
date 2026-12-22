---
id: BL-7071
title: Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpConnectionSend.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7071 — Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows

## Goal

Upstream cases 2402, 2404 and 2406 (HTTP/2 over HTTPS) pass on every run on Windows.

## Context

CI run 51029111015, commit 0f13ed4c0b (BL-6979), Windows: all three cases "did not finish within 30 seconds" on every attempt; Linux and macOS passed, and so did Windows at ef07eaf2d6. The commits between change HTTP/2 code only in BL-6979, which also changed `HttpConnectionSend`; BL-6978 changed GOAWAY handling shortly before, so an intermittent hang from either is possible. Find the cause; do not raise the time limit or take a case off the list.

## Acceptance criteria

- [ ] The cause of the hang is named in Notes, with how it was reproduced or why it cannot be.
- [ ] A deterministic unit test pins it.
- [ ] The three cases pass 20 times in a row on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

**The cause is not proven, and nothing is fixed.** Measured 2026-12-22 at 724cee8b2a, Release build, on Windows 11.
"http/2 rows" are the 11 ratchet rows of `TestCategory=http/2`, which include 2402, 2404 and 2406; "full" is all of
`Curl.Conformance.UnitTests`. "Four cores" is `DOTNET_PROCESSOR_COUNT=4` with affinity to four cores.

| Load | Runs | Result for 2402, 2404 and 2406 |
|---|---|---|
| http/2 rows, 32 logical processors | 20 | all passed, slowest row 1.7 s |
| http/2 rows, four cores | 10 | all passed |
| full, four cores | 5 | all passed |
| http/2 rows, four cores with 8 busy processes | 20 | 2402's first attempt passed 20 s in 6 runs, and in one of them it failed both attempts; 2404's first attempt did in one; 2406 never |
| full, four cores with 8 busy processes | 3 | all passed, 2402 and 2404 in 12-13 s in the first run (0.25 s unloaded) |
| http/2 rows, four cores, `DOTNET_GCHighMemPercent=5` | 20 | all passed |
| full, same | 3 | all passed (a fourth was stopped by hand) |
| http/2 rows, same, with 8 busy processes | 12 | all passed |

- Processor contention makes 2402 and 2404 slow enough to fail, but 2406's CI failure was never reproduced.
- CI's log does not show a starved runner: `Curl.Networking.UnitTests` (1 m 33 s) and the FTP tests (2 m 2 s) took as long
  as in green runs, while the Conformance process took 4 m 25 s instead of about 1 m 15 s. Two attempts limited to
  30 s each took 94 s, so timer callbacks ran late in that process. That resembles the thread-pool starvation of
  BL-6294, but no dump exists to show it.
- BL-6294's fix relies on the pool adding threads for blocked waits. A probe with 40 blocked work items on four processors
  showed that it stops doing so above the garbage collector's high-memory threshold (5 threads in 5 s, not 40). Whether CI's runner
  was above it is unknown, and simulating it did not reproduce the failure.
- Read, and no route to a hang in these cases found: BL-6979 (only the HTTP/2 proxy tunnel and the wording of failed
  sends), BL-6978 (acts only on a GOAWAY) and BL-6976 (compares identities when the pool is searched). Between
  ef07eaf2d6 and 0f13ed4c0b there is only BL-6979. Windows also passed at 92070683a7, 7750375c9f and 68acf30af4, which hold all three.

Next step: have the harness record the thread pool's thread count, pending work items and memory load, or a process
dump, when a case passes its hang limit, so the next CI failure names what the pool was waiting on.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 36721a84 d8d42033 b867d7fa c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Cause not proven; stopped for a reboot. Runs, what is ruled out and the next step are in Notes.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 36721a84 d8d42033 b867d7fa c271975f efc6e1b7.
