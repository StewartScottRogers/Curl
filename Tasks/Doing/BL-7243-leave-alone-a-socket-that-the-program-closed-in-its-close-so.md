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
completed:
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

- [ ] A close-socket callback that closes the socket is not followed by a shutdown or close of the same number.
- [ ] The behaviour for a callback that does not close the socket is decided and recorded in an ADR that amends ADR-0842.
- [ ] A focused unit test in `Curl.Engine.UnitTests` that failed before the fix pins it; changed libraries stay inside the four quality gates.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: e1ad5116 be8902e7 e8539de5 efc6e1b7.
