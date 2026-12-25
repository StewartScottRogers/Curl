---
id: BL-7309
title: Drop the closing connection #-1 line -v writes after a refused LDAP URL in the OpenLDAP build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7309 — Drop the closing connection #-1 line -v writes after a refused LDAP URL in the OpenLDAP build

## Goal

`curl -v` of an LDAP URL the OpenLDAP build refuses writes only the refusal line, as curl 8.24.0 does.

## Context

Measured by lane 5 on 2026-12-24 (BL-7193) with `i81b4u/byo-curl:8.24.0-2026121601`: `curl -v -u : ldap://127.0.0.1:1/x` and `curl -v "ldap://127.0.0.1:1/x??bad"` write `* LDAP local: ...` and the `curl:` line only. The built Curl on Linux writes `* closing connection #-1` between them (`LdapProtocolHandler`, `LdapVerboseLines.NoConnection`, measured earlier against curl 8.18.0).

## Acceptance criteria

- [x] A unit test pins the `-v` lines of a refused LDAP URL in the OpenLDAP build, without the closing line.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Remeasured with curl 8.24.0 (OpenLDAP 2.7.2): refused URLs write the refusal line and no closing line. Removed the line and `LdapVerboseLines.NoConnection`; ADR-0166 notes it. LDAP unit tests pass on Windows and Linux, Console and Conformance pass, gate 100/100 with 0 failing members. `dotnet format` reports a missing final newline in `FitnessStd306Tests.cs`, a file this task did not change. Seen beside it and filed: BL-7358.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 50aa150a c271975f.
- 2026-12-24: Doing -> Done. CI run 51718986965 passed
