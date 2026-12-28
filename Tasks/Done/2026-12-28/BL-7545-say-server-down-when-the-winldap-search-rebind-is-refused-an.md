---
id: BL-7545
title: Say Server Down when the WinLDAP search rebind is refused and the connection stays open, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7545 — Say Server Down when the WinLDAP search rebind is refused and the connection stays open, as curl 8.24.0 does

## Goal

A WinLDAP search rebind the server refuses ends exit 39 `LDAP remote: Server Down`, as curl 8.24.0 does.

## Context

Found by BL-7423. `LdapProtocolHandler.SearchOnNewConnectionAsync` said `Unavailable` for every rebind that did not succeed.

## Acceptance criteria

- [x] A unit test pins exit 39 `Server Down` for a refused rebind over `ldap` and `ldaps`.

## Notes

- 2026-12-28, curl 8.24.0 (Windows) against a mock server on this computer: rebind resultCode 1, 8, 49 and 53, over ldap and ldaps, connection left open or closed after the refusal: all 16 are exit 39 `Server Down`. The built Curl matches (49, both schemes, both endings). The older test row that pinned `Unavailable` for a refused rebind over ldaps was wrong and is replaced; a rebind the server closes on instead of answering stays `Unavailable`. Ldap tests 1070 passed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-28: Doing -> Backlog. Criterion made more exact after the claim; claimed again to close.
- 2026-12-28: Backlog -> Doing. Criteria at claim: f2b609b2.
- 2026-12-28: Doing -> Done. CI run 52356499357 passed
