---
id: BL-7358
title: Refuse malformed LDAP --login-options only after connecting, as the OpenLDAP build of curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7358 — Refuse malformed LDAP --login-options only after connecting, as the OpenLDAP build of curl 8.24.0 does

## Goal

`curl -v --login-options zz ldap://host/x` in the OpenLDAP build connects first and then exits 49, as curl 8.24.0 does.

## Context

Measured 2026-12-24 by lane 7 with `i81b4u/byo-curl:8.24.0-2026121601`: with a listener, `-v -u a:b --login-options zz` (and `"AUTH="`) writes the connect lines and `* closing connection #0`, sends no byte, and exits 49 `Malformed option provided in a setopt`; with nothing listening it exits 7. Curl refuses before connecting (`LdapProtocolHandler.RefuseBeforeConnecting`, STD-184, measured with 8.18.0).

## Acceptance criteria

- [x] Unit tests pin the connect-then-exit-49 order, the `-v` lines and exit 7 for a refused connection, measured with curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(ldap): BL-7358 ...`. Cause: the OpenLDAP dialect checked `--login-options` before connecting. Measured again with curl 8.24.0 (Linux, `i81b4u/byo-curl:8.24.0-2026121601`, listener in the same container): connect (`ldaps` handshake included), `* closing connection #0`, no byte sent, exit 49; a refused connection is exit 7; a URL libldap refuses before connecting stays exit 3. Unit tests pin the order; gates passed. Built Curl was not run on Linux. No ADR.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: e993ed80 c271975f.
- 2026-12-26: Doing -> Done. CI run 52068962962 passed
