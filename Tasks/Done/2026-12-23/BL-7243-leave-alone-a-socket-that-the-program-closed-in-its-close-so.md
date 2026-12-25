---
id: BL-7243
title: Leave alone a socket that the program closed in its close-socket callback
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/SocketCallbackConnection.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CurlSocketCloser.cs, Transfer/Engine/Curl.Engine.UnitTests/CurlSocketCloserTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7243 — Leave alone a socket that the program closed in its close-socket callback

## Goal

When a program's `CURLOPT_CLOSESOCKETFUNCTION` closes the socket, the engine does nothing more to that socket's number.

## Context

libcurl calls the close-socket callback in place of `close()`, so a program following its documentation closes the socket there. The engine then still
shuts down and closes the same number (`SocketCallbackConnection.DisposeAsync`, ADR-0842 point 3). If another thread has been given the number by
then, the engine shuts down or closes that thread's socket. BL-7216 measured on Linux that a shutdown on a reused number makes a listener's
`AcceptAsync` fail with `Invalid argument`.

ADR-0842 accepts this because ".NET gives no way to hand a socket's ownership away". `SafeHandle.SetHandleAsInvalid` may be one: check it. The connection
over the socket also has to end without touching the number, and a callback that only looks at the socket must not leak it
(real libcurl leaks it then; decide which to follow). Read in the code by session lane 4 while working BL-7216, not measured in the engine.

## Acceptance criteria

- [x] A close-socket callback that closes the socket is not followed by a shutdown or close of the same number.
- [x] The behaviour for a callback that does not close the socket is decided and recorded in an ADR that amends ADR-0842.
- [x] A focused unit test in `Curl.Engine.UnitTests` that failed before the fix pins it; changed libraries stay inside the four quality gates.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The close-socket callback now stands in for the close, as libcurl documents it. The engine lets go of each socket as it is created and uses it by
  number, so it neither shuts it down nor closes it once the callback has run. ADR-1836 records this and amends ADR-0842 and ADR-0845.
- A callback that does not close the socket leaves it open, as in libcurl. That comes from libcurl's documentation and source, and was not measured.
- `SafeHandle.SetHandleAsInvalid` does let go of the socket. Disposing the `Socket` afterwards never returns on Windows, so that object is left alone.
- Other places that borrow a socket's number were checked, and three faults found there are tasks of their own.
- No run with the built curl: only a program that uses the library can set this callback. The tests use real loopback sockets.
- Commits `88a71aef40` and `a2a75183fd`. The second splits `AttemptSocketOpener.DecisionFor`, which coverage measured at complexity 12.
- After the rebase onto `a5988ddd9c`: fast tests pass, and `Measure-CodeQuality.ps1` over this lane's test runs shows Engine, Networking and
  Abstractions with no failing member. The whole-solution box above is left for CI.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: e1ad5116 be8902e7 e8539de5 efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
