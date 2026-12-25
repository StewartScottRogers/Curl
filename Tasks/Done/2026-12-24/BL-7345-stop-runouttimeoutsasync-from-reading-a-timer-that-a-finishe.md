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
completed: 2026-12-24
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

- [x] The cause is shown by making the test fail with the message above, for instance by widening the gap between the check and the read.
- [x] The helper goes back to waiting when no timer is due, and the tests of the class pass 100 times in a row.

## Notes

- Cause shown: with the gap between the check and the read widened by a short real wait in the helper, 1 of 3 runs of the class failed in
  `ResolveWithFailureReasonAsync_ASilentFirstServer_AsksTheSecondAfterTwoSeconds` with `Nullable object must have a value`, the message seen before.
  An answer that arrives in the gap ends its query, which removes the only timer.
- Fix: the helper advances the clock only when a timer is due, and otherwise goes back to its waiting loop. Test code only.
- With the fix and the same widened gap 5 of 5 runs of the class passed; with the fix alone, 100 of 100 (46 tests each).
- Fast tests on the fix, none failed: Networking 7469 on Windows and 7432 on Linux, Conformance 4713 on Windows. Not run on macOS.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5491a3fe df1f9eac.
- 2026-12-24: Doing -> Done. CI run 51688091782 passed
