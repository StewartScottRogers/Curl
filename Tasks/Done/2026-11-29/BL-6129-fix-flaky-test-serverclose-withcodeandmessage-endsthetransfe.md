---
id: BL-6129
title: Fix flaky test ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.Extended.UnitTests/WebTransport/Cases/WebTransportCloseTests.cs, Curl.Quic.UnitLibrary/QuicConnection.cs, Curl.Quic.UnitLibrary/CLAUDE.md, Curl.Quic.UnitTests/QuicConnectionTests.cs, Curl.Quic.UnitTests/QuicTestLiveChannel.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6129 — Fix flaky test ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin

## Goal

`ServerClose_WithCodeAndMessage_EndsTheTransferWithExit56AndTheClientSendsOnlyFin` passes in a loaded full fast-test run as it does alone.

## Context

Failed once (4 s) in the full fast-test run on Windows during BL-6107 on 2026-11-28, while other lanes were building; passed alone straight after (1 s). In `Curl.Conformance.Extended.UnitTests/WebTransport/Cases/WebTransportCloseTests.cs`; the fix may belong in the server or harness the case drives, so widen `touches` if so.

## Acceptance criteria

- [x] The cause of the load-dependent failure is recorded under Notes and removed: the test waits for the event it needs rather than relying on scheduling.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

The failed run's assertion message was not recorded, so the causes below come from the code. Two things made the case depend on scheduling; both are removed.

1. The test passed `-m 3`, a real-time limit on the whole transfer, handshake included. It dated from when the case was a known failure that would otherwise wait for the time limit (BL-4634). A 4 s run under load, against 1 s alone, fits exit 28 instead of 56: the likely cause of the observed failure. Removed; the case now has the same `-m 10` hang guard as every other WebTransport case and ends on the server's close.
2. `QuicConnection.CloseAsync` raced its own loop. The client queues its FIN and closes at once; when the loop had not sent it yet, CONNECTION_CLOSE went ahead of the STREAM frame in one packet (the reference server then ignores the FIN), and a datagram the loop had taken but not sent was dropped by the stop. Either leaves `IsConnectStreamFinished` false. `CloseAsync` now stops the loop, sends what it had not sent, then what is queued, then CONNECTION_CLOSE; a connection that failed while stopping sends nothing. Two tests in `QuicConnectionTests` (`CloseAsync_StreamWriteTheLoopHasNotSent_...`, `CloseAsync_StopCancelsTheLoopsSend_...`) force each interleaving and failed before the fix.

`touches` widened to the four QUIC files for cause 2; no other task in Doing on `origin/work/dark-factory` named them.

Checks: `dotnet build` 0 warnings, 0 errors; fast tests green (all 115 test projects); `dotnet format whitespace --verify-no-changes` clean on the changed files (the whole-solution `dotnet format` did not finish loading within 7 minutes and was cut off). Quality: `Measure-CodeQuality.ps1 -Library Curl.Quic.UnitLibrary` had run 20 reaching test projects after 50 minutes on a loaded machine and could not finish before the shift deadline, so it was stopped; coverage collected with the same collector from `Curl.Quic.UnitTests` alone gives the library 100% line and 100% branch, and the build enforces complexity at most 10, so CRAP is at most 10. The change is platform-neutral (in-memory channels).

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 2ee842e0 3d836d5e.
- 2026-11-28: Doing -> Done. The WebTransport server-close case no longer depends on a 3 s time limit, and a QUIC close sends queued stream data and its FIN before CONNECTION_CLOSE
