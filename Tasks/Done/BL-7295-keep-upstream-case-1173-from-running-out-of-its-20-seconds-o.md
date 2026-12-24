---
id: BL-7295
title: Keep upstream case 1173 from running out of its 20 seconds on a slow CI computer
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest1173Script.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamTest1173ScriptTests.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7295 — Keep upstream case 1173 from running out of its 20 seconds on a slow CI computer

## Goal

`test1173` finishes well inside its 20 second limit on a slow, busy CI computer, so it no longer turns a sound commit red.

## Context

A red run keeps every finished task open and blocks the merge to `master`. Measured from the CI logs:

- Run 51531539902 (ee8be1cb55, 2026-12-24), `Build and test (windows-latest)`: the only failure of that job was `test1173: Man page syntax checks`, "curl did not finish within 20 seconds"; the test took 43 s. The process had used 51.6 s of processor time on 4 processors at 11.1 s and 52.7 s at 22.9 s, with no work waiting at the first sample and 27 items at the second. So hardly any processor time was spent in the 12 seconds between: the case was starved or waiting, not computing.
- `Curl.Conformance.UnitTests` took 5 min 23 s in that run, against 1 min 13 s, 1 min 18 s and 3 min 36 s in the Windows jobs of runs 51497353494, 51504723772 and 51522980385, which passed. No file under `Conformance/` changed between c69251126c, which passed, and ee8be1cb55.
- It failed on Windows once before, in run 45065328172 (BL-5760), and could not be reproduced: 409 ms alone.

A slow computer is the likely cause, not a proven one. The case interprets upstream's `test1173.pl` over all the vendored man pages (`UpstreamTest1173Script`, BL-3411, BL-3420), reading many files. Find out what it waits for before changing anything.

## Acceptance criteria

- [x] Notes name what the time goes to, measured with the processor kept busy by other work, or say plainly that it could not be reproduced and what was tried.
- [x] The cause is removed, or the case does measurably less work or waiting, with the figures before and after in Notes.
- [x] The case still checks everything upstream's script checks, and the 20 second limit of the other cases is unchanged.
- [x] `Curl.Conformance.UnitTests` passes on Windows and Linux.

## Notes

**What the time goes to** (reproduced, 2026-12-24, Windows, 32 cores; the probe was a throwaway test, not committed).
The case is computing, not waiting on anything of its own: `Check` is one synchronous thread that reads the 527
curldown pages, converts them and scans 38,545 lines. It starves when the processor is busy.

- Idle: `Check` took 0.36 to 0.69 s of wall time.
- With the test process pinned to 4 cores beside 36 spinning threads of its own (below-normal priority, under 50 s):
  `Check` took 20.7 s and 25.8 s on a computer that other lanes were also loading, past the 20 s limit.
- Scanning was most of it. Three patterns that start `^(.*)` backtracked over every line, although they can only match
  lines holding `\f`, `curl_` or `CURL`; they, with the see-also reference and the trailing comma ones, were the
  costliest of the 26 patterns. Reading the pages is most of the conversion's time.

**Fix.** Each of those three patterns, the heading patterns (all start with a period) and the trailing-space check
now runs only on a line holding the text it needs; the trailing-space pattern became two `EndsWith` calls. The
findings are the same by construction: each literal is one the pattern cannot match without.

**Figures, before and after.**

- Processor time per `Check`, 20 in a row, idle: 208 ms before, 139 ms after (an earlier pair: 256 ms and 173 ms).
- Under the busy threads, run back to back: 2.07, 2.06 and 2.36 s before; 1.11, 1.33 and 2.11 s after.
- The first pair of loaded runs, at different times and so under different outside load: 20.7 and 25.8 s before,
  2.4 to 3.6 s after. The back-to-back pair is the fair comparison.
- Allocation per `Check` is unchanged at about 37 MiB.

**Linux** (`mcr.microsoft.com/dotnet/sdk:10.0`, committed tree): 4707 passed, 6 skipped, 1 failed as root (`test615`, an
upload to a read-only file, which root may write); `test615`, `test1173` and its unit tests pass as user 1000.
**Windows:** 4713 passed, 1 skipped. Gates for `Curl.Conformance.UnitLibrary`: 0 failing members.

A computer slow enough can still pass any limit; what is left is mostly opening and reading the 527 pages, which
`test1140` and `test1222` also do.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 97fd65ed f4ad73b6 a8224079 052b8b23.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
