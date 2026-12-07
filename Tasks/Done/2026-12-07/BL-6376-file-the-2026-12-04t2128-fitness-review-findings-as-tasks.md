---
id: BL-6376
title: File the 2026-12-04T2128 fitness review findings as tasks
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6376 — File the 2026-12-04T2128 fitness review findings as tasks

## Goal

Every finding in `Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md` has its own task in `Tasks/Backlog`, ready for a lane.

## Context

An outside fitness review of commit `10825506c7` (the ADR-1540 folder-move merge) against curl 8.23.0, received 2026-12-04 from the third-party review session and kept in the repository at `Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`.

- Part A (`STD-`): 1 High (STD-287), 6 Medium, 18 Low.
- Part B (`EXT-`): 6 Medium, 6 Low.
- Partly fixed or unfixed earlier findings keep their IDs: STD-250, STD-253, STD-269, STD-271. Their earlier tasks are Done, so each gets a new task for what remains.
- New IDs: STD-279 to STD-299 and EXT-141 to EXT-152. Source paths in the report already use the nested layout.

File them the way `418e69528f` filed the 2026-12-02T1448 review: one task per finding, titled `Fitness review 2026-12-04T2128 finding <ID>: <summary>`, carrying the finding's repro, expected and actual output, likely location and acceptance check, with `touches` naming the likely files. Before filing, search the board (`task-find`) for an open task that already covers a finding and add to it instead.

Priorities: STD-287 High; the report's four blockers (STD-287, STD-288, EXT-147, EXT-150) and four "before drop-in" items (EXT-141, EXT-146, EXT-148, STD-286) High; other Medium findings Normal; Low findings Low. STD-286 and STD-298 each allow either a fix or an ADR recording the difference; the task says so. The review copy stays in `Documentation/Reviews/` as the record.

## Acceptance criteria

- [x] Each of the 37 findings (STD-250, STD-253, STD-269, STD-271, STD-279 to STD-299, EXT-141 to EXT-152) is named by exactly one task in `Tasks/` (new, or an existing open task it was added to).
- [x] Each filed task carries its finding's repro, expected output, actual output, likely location and acceptance check from the report.
- [x] `task-board.ps1 check` reports no errors after filing.
- [x] `Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md` is still in the repository.

## Notes

Filed BL-6377 to BL-6413: one task per finding, none added to an existing task (no open task covered any). High: BL-6377 (STD-287), BL-6378 (STD-288), BL-6379 (EXT-147), BL-6380 (EXT-150), BL-6381 (EXT-141), BL-6382 (EXT-146), BL-6383 (EXT-148), BL-6384 (STD-286).

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: d9bc0f39 7c9ae155 5262dc42 0e0538b9.
- 2026-12-04: Filed the 37 findings as BL-6377 to BL-6413; task-admin check shows no problem in them.
- 2026-12-04: Doing -> Done. Filed the 37 fitness review findings as BL-6377 to BL-6413
