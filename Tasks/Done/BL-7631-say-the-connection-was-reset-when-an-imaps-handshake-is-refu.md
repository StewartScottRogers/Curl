---
id: BL-7631
title: Say the connection was reset when an imaps handshake is refused and reset at once on Windows
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7631 — Say the connection was reset when an imaps handshake is refused and reset at once on Windows

## Goal

When an `imaps` handshake is refused and reset at once, Curl on Windows says what curl 8.24.0 says.

## Context

Left over from BL-7607 (its Notes): measured on loopback, Curl says the receive was aborted where curl says the connection was reset. See ADR-1558.

## Acceptance criteria

- [x] The case is measured again with curl 8.24.0's Schannel build, at least 20 runs.
- [x] Curl gives the answer curl gives in most runs, or ADR-1558 names why it cannot.
- [x] Unit tests pin the rule, and the changed libraries stay inside the four quality gates.

## Notes

Commit: `fix(tls): BL-7631 ...`. Measured with curl 8.24.0 (Schannel) and the native build, 20 runs a case, `imaps://` against a refusing .NET TLS 1.2
server on loopback. Cause: the lost receive was always worded `aborted`; curl says `reset` when nothing was sent. Curl's most frequent answer is now
curl's in 26 of 28 cases; ADR-1558's BL-7631 addition names the other two. Existing tests of the aborted receive now send a byte first, as https does.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 90202843 3f2ff4aa ee6985c8.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
