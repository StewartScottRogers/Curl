---
id: BL-7561
title: Keep the port of the refused loopback dial test from being taken
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/TcpDialerFailedConnectLocalEndTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7561 — Keep the port of the refused loopback dial test from being taken

## Goal

No other program or test can answer the connect that `DialAsync_ARefusedLoopbackConnect_NamesTheLocalAddressAndPort` expects to be refused.

## Context

It failed once in lane 6's full local run on 2026-12-28 and then passed 4 of 4. The test stops its listener before it dials, so another test running at the same time can get that port. That this happened is likely, not proven. A socket that is bound and never listens keeps the port and still refuses the connect.

## Acceptance criteria

- [x] The test holds the port for as long as it dials, and the connect is still refused, on Windows and Linux.
- [x] Other tests in `Curl.Networking.UnitTests` that free a port and then expect a refusal are changed the same way, or Notes say why not.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Done in a26e3691f8, session lane 6, 2026-12-28. The test now uses `Fakes/RefusedLoopbackPort` (BL-4368, BL-4370), which was already there: it holds the client end of an open loopback connection, so the port stays taken and nothing listens on it.
- Not a socket that is only bound: it is refused on Windows and Linux too, but macOS drops the SYN and the connect times out (BL-4370). This test leaves macOS out; the helper is shared with tests that do not.
- Measured 2026-12-28, five dials each to a stopped listener's port, a bound socket's port and the helper's port. Windows: all `ConnectionRefused`, local end 0.0.0.0, 2013 to 2051 ms, no difference between the three. Linux (Docker, Ubuntu 24.04): all `ConnectionRefused`, 127.0.0.1, 0 to 1 ms. 40000 binds to port 0 never got the held port on either.
- The failed run ended after 4 ms, and a refusal on Windows takes 2 s, so that connect was not refused. That fits a port taken by another listener; the listener itself was not seen.
- Other tests in `Curl.Networking.UnitTests`: no other one frees a port and then expects a refusal. The four that need a real refusal use the helper already (two in `SocketOpenerTcpDialerTests`, one each in `TcpConnectorRefusedConnectTests` and `TcpDialerGivingSocketsTests`); the rest get theirs from a fake.
- Checks: solution build clean, 72346 fast tests passed on Windows; this test class passed on Linux in Docker. No GitHub check: only a test changed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: cad3c483 31393953 efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52399292969 passed
