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
completed:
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

- [ ] Notes name what the time goes to, measured with the processor kept busy by other work, or say plainly that it could not be reproduced and what was tried.
- [ ] The cause is removed, or the case does measurably less work or waiting, with the figures before and after in Notes.
- [ ] The case still checks everything upstream's script checks, and the 20 second limit of the other cases is unchanged.
- [ ] `Curl.Conformance.UnitTests` passes on Windows and Linux.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 97fd65ed f4ad73b6 a8224079 052b8b23.
