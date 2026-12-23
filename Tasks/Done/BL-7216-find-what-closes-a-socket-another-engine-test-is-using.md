---
id: BL-7216
title: Find what closes a socket another engine test is using (Cgr145Tests on Linux CI)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/Cgr145Tests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/SocketCallbackConnection.cs, Transfer/Engine/Curl.Engine.UnitLibrary/SocketCallbackConnector.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7216 — Find what closes a socket another engine test is using (Cgr145Tests on Linux CI)

## Goal

Nothing in the engine or its tests closes a socket handle it no longer owns, and `Cgr145Tests` passes on every platform.

## Context

CI run 51363448781 (ecca544c50), Build and test (ubuntu-latest): `ConnectAsync_SockoptReturnsErrorWithoutOpenSocket_ClosesTheSocketItSawAndMakesNoConnection` threw `SocketException: Invalid argument` from `listener.AcceptAsync` at Cgr145Tests.cs:92, 14 ms into the test. The other 3,616 tests of the project passed. The commit changed FTP texts and data endings; whether it matters here was not checked. The same test passed in CI run 51358501764 (24b97cee89).

On Linux `accept` answers EINVAL when the handle is not a listening socket. The test had just made that listener, so one explanation is that something else closed the handle's number and it was given to another socket. That is a suspicion, not a finding. The same test failed once before on Windows with an interrupted blocking call in `listener.Poll` (BL-5619), which a close from elsewhere can also cause; that time only the test was changed.

If a double close is in `SocketCallbackConnection`, `SocketCallbackConnector` or another production class, a program that uses Curl.Api or Libcurl could lose an unrelated socket or file, so look at production code first.

## Acceptance criteria

- [x] Notes name the cause with evidence, or list each place that closes a raw handle and why it can close it only once.
- [x] A focused unit test that failed before the fix pins the cause; if only a test was at fault, that test no longer closes a handle it does not own.
- [x] The failure is not hidden by catching the exception or by a retry.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 4 in the two commits titled `fix(engine): BL-7216 ...` and `fix(networking): BL-7216 ...`. Lane 3's patch (below) was
checked on its own and taken; ADR-0842 point 3 is reworded, no new ADR.

- Cause: two defects, each able to shut down or close a socket number that now belongs to something else. The CI failure itself was not caught
  in the act, so which of them (if either) hit it is not known.
  1. The engine closed its own socket before the connection that borrows it, so the connection's `shutdown` went to a freed number.
  2. A happy-eyeballs attempt that connected after another had won was closed without `ITcpSocketOpener.SocketClosed`. The opener then took
     the last socket it had opened for the winner's, so the wrong socket could be closed. `AddressFamilyRace` now tells it.
- Measured on Linux (Ubuntu under WSL, .NET 10.0.401) with a small program that uses the same socket calls: closing the owned socket first, the
  next listener got the same number, 45, and its `AcceptAsync` threw `SocketException: Invalid argument`, CI's message. Closing the connection
  first, the listener also got 45 and waited undisturbed.
- Three tests fail on the old libraries and pass now: two in `CurlSocketCloserTests`, one in `TcpConnectorTests.HappyEyeballs`.
- The order callback, connection, socket keeps ADR-0610 and ADR-0842 point 2: the callback still sees the socket open.
- Engine 3,650 passed, Networking 6,620 (its one failure on the last run is the BL-7223 test that BL-7244 covers), Console 3,929, Conformance 4,712 (before the last rebase); no failing member in the Engine and Networking gates. All on Windows:
  the engine tests were not run on Linux here. `Cgr145Tests` is unchanged, with no catch or retry.
Findings of session lane 3 (2026-12-23), which had worked on this before it became lane 4's. Nothing of it is on the branch yet.

- Likely cause, found by reading, not caught in the act: `SocketCallbackConnection.DisposeAsync` closes the engine's own socket
  (`closer.Close()`) first and the inner connection second. The inner connection holds only that socket's number (`ownsHandle: false`),
  so its closing `shutdown` goes to a number the system may by then have given to another socket. On Linux, `shutdown` on a listener
  makes `accept` answer EINVAL, which would explain the CI failure. That last step was not measured on Linux.
- A finished patch is commit 7ba416b5b8, reachable from `origin/lane-work/lane-3` (`git cherry-pick 7ba416b5b8`): the callback is told,
  then the connection is closed, then the socket; `TcpDialer.DialSuppliedSocketAsync` also drops its view of the socket when the connect
  is cancelled, not only when it fails; ADR-0842 point 3 reworded. Two of its three new tests in `CurlSocketCloserTests.cs` fail on the old code. With the
  patch and lane 3's two other fixes together, on 7db7d35449, the engine tests (3,634), the consumer tests and the Engine and Networking
  gates passed. It has not been checked on its own.
- Places that own a raw handle: `DarwinFastOpenConnect` (its own duplicate), `PhysicalFileSystem`, `RawByteFileName` and
  `WindowsFileTimeReader` (each the handle it just opened). Every other `SafeSocketHandle` is `ownsHandle: false`.
  `SocketCallbackMultiplexedConnection` and `CallbackPendingConnection` already close the inner connection first.
- Left open by ADR-0842 point 3: a program whose own close callback closes the handle, which the engine then closes too.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b86f77fc 1c9e336e 446c1b02 c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51458264845 passed
