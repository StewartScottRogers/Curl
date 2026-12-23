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
completed:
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
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause, found by reading and pinned by a test, not caught in the act: `SocketCallbackConnection.DisposeAsync` closed the engine's own
  socket first and the connection second. The connection holds that socket's number only (`ownsHandle: false`), so its closing
  `shutdown` went to a number the system may by then have given to another socket. `shutdown` on a Linux listener makes `accept`
  answer EINVAL, which is the CI failure.
- Fix in 7ba416b5b8: the callback is told, then the connection is closed, then the socket. `TcpDialer` also drops its view of a supplied
  socket when the connect is cancelled, not only when it fails.
- Places that own a raw handle: `DarwinFastOpenConnect` (its own duplicate), `PhysicalFileSystem`, `RawByteFileName` and
  `WindowsFileTimeReader` (each the handle it just opened). Every other `SafeSocketHandle` is `ownsHandle: false`.
- Left as ADR-0842 point 3 accepts it: a program whose own close callback closes the handle, which the engine then closes too.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b86f77fc 1c9e336e 446c1b02 c271975f efc6e1b7.
