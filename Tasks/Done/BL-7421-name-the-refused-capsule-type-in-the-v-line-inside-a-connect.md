---
id: BL-7421
title: Name the refused capsule type in the -v line inside a CONNECT-UDP tunnel as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7421 — Name the refused capsule type in the -v line inside a CONNECT-UDP tunnel as curl does

## Goal

A capsule curl does not take, inside a CONNECT-UDP tunnel, writes curl's `-v` line naming its type.

## Context

Seen beside BL-7394 (ADR-1986): for a capsule of type 33, curl 8.24.0's `-v` writes `* Error! Invalid capsule type: 33` before exit 56; Curl gives the exit code and error line but not that one.

## Acceptance criteria

- [x] A capsule of another type writes curl's `-v` line naming the type, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

`CapsuleDatagramChannel` now writes curl's line for the capsule it refuses, worded from curl 8.24.0's
`lib/vquic/capsule.c`: the type byte (`Error! Invalid capsule type: 33`), and from the same function the context ID
(`%02x`) and a capsule length of 0. The type line is what BL-7394 measured; the other two are from the source only.
Gates: `Curl.Networking.UnitLibrary` 100/100, 0 failing members.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 16c989f2 c271975f.
- 2026-12-27: Doing -> Done. CI run 52088108707 passed
