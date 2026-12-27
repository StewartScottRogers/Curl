---
id: BL-7405
title: Fix the dotnet format failures in the Ws tests and Core AltSvc sources
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests, Transfer/Core/Curl.Core.UnitLibrary/AltSvc]
requirement: none
created: 2026-12-25
completed:
---
# BL-7405 — Fix the dotnet format failures in the Ws tests and Core AltSvc sources

## Goal

`dotnet format --verify-no-changes` passes for the two projects.

## Context

Seen in BL-7139 and BL-7273: import order in WsProtocolHandlerStopsAtCloseTests.cs; whitespace in AltSvc/AltSvcAlpnToken.cs and final newline in AltSvc/AltSvcDestinationHost.cs.

## Acceptance criteria

- [ ] `dotnet format --verify-no-changes` exits 0 for Curl.Original.Protocol.Ws.UnitTests and Curl.Core.UnitLibrary.

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: ffc75135.
