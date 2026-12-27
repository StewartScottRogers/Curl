---
id: BL-7409
title: Carry a WinLDAP bind or logon over a reconnect and wait 30 seconds on a silent server, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests]
requirement: none
created: 2026-12-26
completed:
---
# BL-7409 — Carry a WinLDAP bind or logon over a reconnect and wait 30 seconds on a silent server, as curl 8.24.0 does

## Goal

On Windows, after an LDAP server closes the connection, a bind or logon that succeeds on a reconnect carries on, and a silent server is waited on for 30 seconds, as curl 8.24.0 does.

## Context

Left out of BL-7359 (ADR-1954). Read, not reproduced in Curl: curl 8.24.0 (WinLDAP) carries a bind or logon on over its new connection, and waits 30 seconds against a server that reconnects and answers nothing before it prints `Timeout` (simple bind) or `Server Down` (search). Curl does not reconnect for a bind and does not wait.

## Acceptance criteria

- [ ] Unit tests pin both behaviours, measured with curl 8.24.0 against a loopback server, with an injected `TimeProvider` for the wait.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 4343c235.
