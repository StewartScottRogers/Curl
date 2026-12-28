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
completed:
---
# BL-7561 — Keep the port of the refused loopback dial test from being taken

## Goal

No other program or test can answer the connect that `DialAsync_ARefusedLoopbackConnect_NamesTheLocalAddressAndPort` expects to be refused.

## Context

It failed once in lane 6's full local run on 2026-12-28 and then passed 4 of 4. The test stops its listener before it dials, so another test running at the same time can get that port. That this happened is likely, not proven. A socket that is bound and never listens keeps the port and still refuses the connect.

## Acceptance criteria

- [ ] The test holds the port for as long as it dials, and the connect is still refused, on Windows and Linux.
- [ ] Other tests in `Curl.Networking.UnitTests` that free a port and then expect a refusal are changed the same way, or Notes say why not.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: cad3c483 31393953 efc6e1b7.
