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
completed:
---
# BL-7368 — Give the upstream cases that are judged by real time a turn with no other test running

## Goal

A conformance case whose postcheck or exit code depends on real time is not judged while the other cases of its assembly run beside it, and a failed 1792 postcheck says the seconds it measured.

## Context

CI run 51715306773 (6ad44c73d6, windows-latest, attempt 2) failed "test1792 [ftps]: FTPS data connection connect timeout includes the 150 wait [26 s]" with "postcheck FAILED: exit code 1" on both attempts. The pool sample at 12.4 s showed 8 pool threads, 43 work items pending and 49.6 s of processor time on 4 processors. The postcheck fails at 2.8 s where --connect-timeout is 2 s. The cause is read, not proved. See BL-7213 for earlier failures of the case.

## Acceptance criteria

- [ ] The cases judged by real time run with no other test of the assembly running; upstream's 2.8 s limit and the passing list are unchanged.
- [ ] A failed 1792 postcheck names time_total, time_appconnect, their difference and the limit.
- [ ] The case is run under full processor load before and after, with counts.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 497780d5 16fd89b2 ec34c0f6.
