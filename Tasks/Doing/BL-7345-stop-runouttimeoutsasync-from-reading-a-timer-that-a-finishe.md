---
id: BL-7345
title: Stop RunOutTimeoutsAsync from reading a timer that a finished DNS query removed
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/DnsServerResolverTests.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7345 — Stop RunOutTimeoutsAsync from reading a timer that a finished DNS query removed

## Goal

The DNS server resolver's tests do not fail when a query finishes while `RunOutTimeoutsAsync` looks for the next timer.

## Context

Seen once by session lane 6 on 2026-12-24, on Windows, in a run of all the Networking unit tests (7,414 others passed):
`ResolveWithFailureReasonAsync_ASilentFirstServer_AsksTheSecondAfterTwoSeconds` failed with `System.InvalidOperationException: Nullable object must have a value`
at `time.Clock.NextDueAt!.Value` in `RunOutTimeoutsAsync`. That line runs after a check that enough timers are pending and that the lookup
is not complete. A likely cause, read from the code and not reproduced: the second server's answers end both queries after the check, which
removes their timers before the line reads the next one. The clock is a test one, so only the test is at fault if that is right.

## Acceptance criteria

- [ ] The cause is shown by making the test fail with the message above, for instance by widening the gap between the check and the read.
- [ ] The helper goes back to waiting when no timer is due, and the tests of the class pass 100 times in a row.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5491a3fe df1f9eac.
