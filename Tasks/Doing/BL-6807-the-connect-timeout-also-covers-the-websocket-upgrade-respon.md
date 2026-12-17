---
id: BL-6807
title: The connect timeout also covers the WebSocket upgrade response, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6807 — The connect timeout also covers the WebSocket upgrade response, as curl 8.24.0

## Goal

`--connect-timeout` also bounds the wait for the WebSocket upgrade response: a server that reads the request and never answers ends with exit 28 after the connect timeout.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `websockets: extend connecting phase [327]` (case 1925). Measured 2026-12-16 with `Record-CurlExchange.ps1 -Script` (read, then pause 9000) and `--connect-timeout 1 --max-time 6 ws://127.0.0.1:P/`: curl 8.24.0 exits 28 after 1005 ms with `curl: (28) Operation timed out after 1005 milliseconds with 0 bytes received`; Curl exits 28 only at 6057 ms (`after 6057 milliseconds`). See `WsProtocolHandler.cs`.

## Acceptance criteria

- [ ] The probe above ends at the connect timeout with the same text and exit 28; plain HTTP is unchanged.
- [ ] A focused unit test in Curl.Original.Protocol.Ws.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 4c3e90fc ce33301a 5f6ca825.
