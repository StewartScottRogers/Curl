# Handover, 2027-01-01

Check each line against GitHub before acting on it.

## Done since `v1.0.2`

On `work/dark-factory`, not yet on `master`:
- BL-7692: the flaky QUIC test (its fake channel let a cancelled receive take the next failure).
- `SKIP_MACOS_TESTS` is deleted. The 17 macOS failures that had built up are dealt with (BL-7693): six by two fixes in
  `Curl.Networking` (expired intermediates; EC client keys that spell out their curve), ten tests that ask what macOS or
  the test server cannot do are excluded there, and one is a known gap, BL-7694.
- CI run 53103520441 (commit `4a10a9bae4`) passed on all three platforms.

## State

- Board: BL-7694 in `Backlog`, nothing in `Doing`. BL-7647 and BL-7680 are `Deferred`.
- No lanes running.

## Next

1. Merge `work/dark-factory` into `master`: needs approval, and the review of what will be merged first (ADR-0710).
2. The audit is due and has no result: audit `20261231-212811` was stopped for low memory in its first auditor. Run it
   when fewer other sessions are open on the computer, then the gap analysis. Its scratch folders are still beside the clone.
3. BL-7694.

## Closed by Stewart (Close-Factory), 2027-01-01

Stopped with no task in `Doing` and no step half done. BL-7694 is not started. Nothing was merged or released after
`v1.0.2`. The message watcher and its scheduled check were stopped: start them again with the next session.
