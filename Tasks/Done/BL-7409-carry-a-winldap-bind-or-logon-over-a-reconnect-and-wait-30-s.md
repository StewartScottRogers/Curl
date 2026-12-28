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
completed: 2026-12-26
---
# BL-7409 — Carry a WinLDAP bind or logon over a reconnect and wait 30 seconds on a silent server, as curl 8.24.0 does

## Goal

On Windows, after an LDAP server closes the connection, a bind or logon that succeeds on a reconnect carries on, and a silent server is waited on for 30 seconds, as curl 8.24.0 does.

## Context

Left out of BL-7359 (ADR-1954). Read, not reproduced in Curl: curl 8.24.0 (WinLDAP) carries a bind or logon on over its new connection, and waits 30 seconds against a server that reconnects and answers nothing before it prints `Timeout` (simple bind) or `Server Down` (search). Curl does not reconnect for a bind and does not wait.

## Acceptance criteria

- [x] Unit tests pin both behaviours, measured with curl 8.24.0 against a loopback server, with an injected `TimeProvider` for the wait.

## Notes

Commit `fix(ldap): BL-7409 ...`, ADR-1984. Measured with curl 8.24.0 (Windows) against a server on this computer: over `ldap` a closed bind (simple, or the logon's reads and first bind) is made again on a new connection; `ldaps` does not reconnect; a silent simple bind is `Timeout` after 30 s (`ldap` from the start: 30 s for LDAPv3, 30 s for LDAPv2), a silent rebind for the search `Server Down`. The built Curl gave curl's exit and text in the five simple-bind cases run; the logon over a reconnect is unit-tested only, with a fake security package. Not matched and left: the rebind for the search numbers its BindRequest 1 where curl sends 3 (from BL-7359). OpenLDAP (Linux) is unchanged and was not measured for this task. Gates: all consuming test projects passed with one branch gap, closed and re-measured from the LDAP tests (0 failing). Also adds the missing final newline of `FitnessStd306Tests.cs`.

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 4343c235.
- 2026-12-26: Doing -> Done. CI run 52068962962 passed
