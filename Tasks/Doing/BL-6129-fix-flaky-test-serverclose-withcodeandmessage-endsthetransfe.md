---
id: BL-6129
title: Fix flaky test ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.Extended.UnitTests/WebTransport/Cases/WebTransportCloseTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6129 — Fix flaky test ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin

## Goal

`ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin` passes in a loaded full fast-test run as it does alone.

## Context

Failed once (4 s) in the full fast-test run on Windows during BL-6107 on 2026-11-28, while other lanes were building; passed alone straight after (1 s). In `Curl.Conformance.Extended.UnitTests/WebTransport/Cases/WebTransportCloseTests.cs`; the fix may belong in the server or harness the case drives, so widen `touches` if so.

## Acceptance criteria

- [ ] The cause of the load-dependent failure is recorded under Notes and removed: the test waits for the event it needs rather than relying on scheduling.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 2ee842e0 3d836d5e.
