---
id: BL-7591
title: Keep the HTTP login across a --retry attempt that cannot connect
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7591 — Keep the HTTP login across a --retry attempt that cannot connect

## Goal

A `--retry` attempt that never reaches HTTP leaves the kept authentication as curl 8.24.0 leaves it.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (types reviewer), by reading; not measured. `AuthenticationKeptAfter` (`ManagedEasyTransfer.Parsed.cs`, about line 173) rebuilds the kept state from any report, and `FailedConnectReport` (`HttpProtocolHandler.Connecting.cs`, about line 260) sets none of the login members, so a refused connect clears them. Trigger: `--anyauth -u u:p --retry 3 --retry-all-errors`; attempt 1 answers Digest and the connection dies, attempt 2 is refused at connect, attempt 3 starts without `Authorization`. The proxy's state has the same fault. See ADR-2024 (BL-7518).

## Acceptance criteria

- [ ] curl 8.24.0 is measured in that sequence, for the server's and the proxy's login, and Curl sends the same requests and ends with the same exit code.
- [ ] Unit tests pin it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: c8b4b391 5703cfaf c271975f efc6e1b7.
