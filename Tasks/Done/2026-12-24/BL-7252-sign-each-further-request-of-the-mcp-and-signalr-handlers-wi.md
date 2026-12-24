---
id: BL-7252
title: Sign each further request of the mcp and signalr handlers with its own --dpop proof
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitTests, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitTests, Extended/Features/Dpop, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7252 — Sign each further request of the mcp and signalr handlers with its own --dpop proof

## Goal

With `--dpop`, every HTTP request the `mcp` and `signalr` handlers send carries a proof naming that request, with its own `jti`.

## Context

Found while doing BL-7200 (ADR-1832); read in the source, not measured. The hook proves the first request only, and both handlers send `context.Http.Headers` unchanged on later ones (MCP notifications, `tools/list`, `DELETE`; SignalR's WebSocket `GET` after `POST .../negotiate`), so those carry the first proof again. The gRPC handler shows the way: `context.SignedHeadersFor(method, url, headers)` (ADR-1454).

## Acceptance criteria

- [x] Unit tests show that no two requests of one `mcp` or `signalr` transfer share a `jti`, and that each proof's `htm` and `htu` name its request (RFC 9449 section 4.2).

## Notes

Commit "fix(dpop): BL-7252 ...", ADR-1888. Both handlers now sign every request after the first through the transfer's request
signer; SignalR also signs a redirected negotiate. The hook keeps nonces per HTTP origin, so the `signalr` transfer and its
`ws` upgrade share one. The end-to-end tests with the real `--dpop` hook were seen to fail before the fix (the `DELETE`
and the `GET` carried a `POST` proof). Not run against a live server.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 506f06e8.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
