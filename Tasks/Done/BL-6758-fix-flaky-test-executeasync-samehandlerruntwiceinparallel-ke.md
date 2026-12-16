---
id: BL-6758
title: Fix flaky test ExecuteAsync_SameHandlerRunTwiceInParallel_KeepsEachSessionApart in Curl.Original.Protocol.Smtp.UnitTests
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerAdversarialTests.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpProtocolHandler.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6758 — Fix flaky test ExecuteAsync_SameHandlerRunTwiceInParallel_KeepsEachSessionApart in Curl.Original.Protocol.Smtp.UnitTests

## Goal

`ExecuteAsync_SameHandlerRunTwiceInParallel_KeepsEachSessionApart` passes every time, because two parallel `ExecuteAsync` runs of one `SmtpProtocolHandler` share no mutable state.

## Context

The test is in `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpProtocolHandlerAdversarialTests.cs`. It failed once in a post-rebase local run during BL-6743 (2026-12-16) and passed on three reruns. It runs two `handler.ExecuteAsync` calls under `Task.WhenAll` with a `QueuedConnector` handing out two scripted connections in order. Suspects: the test's own stand-ins (`QueuedConnector` and `QueuedTlsProvider` dequeue from a non-thread-safe queue, so the two runs can get the connections swapped, which would make `first.Sent` and `second.Sent` differ in a way unrelated to the handler); static or instance state in `SmtpProtocolHandler.cs` or `SmtpSession.cs` (the kept-connection table in `SmtpKeptConnection`, `MachineHostName`, connection numbering). Decide which it is: a production bug (fix the handler) or a test bug (fix the stand-in or the assertion).

## Acceptance criteria

- [x] The root cause is stated in Notes: which shared state, and whether the fault was in production code or the test.
- [x] The fix is in place; if production code changed, a focused unit test in `Curl.Original.Protocol.Smtp.UnitTests` fails without the fix.
- [x] The test passes 200 times in a row in a repeated run (for example a PowerShell loop of `dotnet test --no-build --filter "FullyQualifiedName~SameHandlerRunTwiceInParallel"`, or a `[DataRow]`-style repeat run locally), with the command and result recorded in Notes.
- [x] `dotnet build Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary -warnaserror` is clean and the whole `Curl.Original.Protocol.Smtp.UnitTests` project is green with `TestCategory!=Integration`; library coverage stays at 100% line and branch.

## Notes

- Root cause (test stand-in, not production): QueuedConnector and QueuedTlsProvider picked the scripted result with Targets.Count - 1 / Handshakes.Count - 1 after an unsynchronised List.Add, so two parallel ExecuteAsync runs could both read the same count and get the same connection (the other never used), leaving one first.Sent empty or doubled. SmtpProtocolHandler holds no shared mutable state. Fix: both fakes take a System.Threading.Lock around add-and-index (and the events list). No production change, so no library gate re-measure.
- Proof: a temporary 3000-iteration loop of the test body failed in 80 ms without the fix and passed with it; then 200 separate runs of dotnet test --no-build --filter FullyQualifiedName~SameHandlerRunTwiceInParallel: 0 failures of 200. Project: 491 passed, 9 skipped, 0 failed.
- BCL survey: if a lock or concurrent collection is needed, use `System.Threading.Lock` or `System.Collections.Concurrent`; nothing curl-specific to hand-build.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 0dd95bce 39454db9 7fae4df3 11be601a.
- 2026-12-16: Doing -> Done. Fixed: test stand-ins QueuedConnector/QueuedTlsProvider now lock add-and-index; 200/200 runs green
