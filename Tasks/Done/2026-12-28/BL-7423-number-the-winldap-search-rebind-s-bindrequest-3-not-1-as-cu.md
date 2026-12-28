---
id: BL-7423
title: Number the WinLDAP search rebind's BindRequest 3, not 1, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapExchange.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-28
---
# BL-7423 — Number the WinLDAP search rebind's BindRequest 3, not 1, as curl 8.24.0 does

## Goal

When a Windows LDAP search is lost and bound again on a new connection, the BindRequest carries the message ID curl 8.24.0 sends.

## Context

Found by BL-7409. `LdapProtocolHandler.SearchOnNewConnectionAsync` makes a new `LdapExchange`, so the rebind is message ID 1; curl 8.24.0 (Windows, WinLDAP) sends 3. The bind reconnect already keeps the IDs going (`LdapExchange.TryContinueOnNewConnectionAsync`).

## Acceptance criteria

- [x] A unit test pins the message ID of the rebind's BindRequest, and of the requests after it, to what curl 8.24.0 was measured to send.

## Notes

- Session lane 2, 2026-12-28, curl 8.24.0 (Windows, WinLDAP) against a mock LDAP server on this computer: bind 1, search 2, server closes; on the new connection bind 3, search 2 again, unbind 4. The built Curl now sends the same. Seen beside it and not changed: a rebind refused with result 49, the connection left open, is exit 39 `Server Down` in curl (3 of 3), `Unavailable` in Curl; filed as a task.

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 1a98e954.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
