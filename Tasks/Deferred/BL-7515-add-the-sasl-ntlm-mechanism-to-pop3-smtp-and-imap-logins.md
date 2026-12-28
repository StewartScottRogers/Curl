---
id: BL-7515
title: Add the SASL NTLM mechanism to pop3, smtp and imap logins
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SaslMechanismPreference.cs, Security/Authentication/Curl.Authentication.UnitLibrary/SaslMechanismRanking.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7515 — Add the SASL NTLM mechanism to pop3, smtp and imap logins

## Goal

Curl offers and performs AUTH NTLM on pop3, smtp and imap where the curl it matches does.

## Context

Found while fixing BL-7465 (ADR-2005). Curl has no SASL NTLM mechanism. Git for Windows curl 8.21.0 sends AUTH NTLM where a server offers it, by default and with --ntlm; the official curl 8.24.0 Windows build and i81b4u/byo-curl:8.24.0-2026121601 have no NTLM and send none. First decide which build each platform matches, by the standing rules, and record it.

## Acceptance criteria

- [ ] The decision for Windows, Linux and macOS is recorded in an ADR with curl measurements.
- [ ] Where that build sends AUTH NTLM, unit tests pin the bytes Curl sends on pop3, smtp and imap.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d168ff27 5ccb8876 aa16e487.
- 2026-12-27: Doing -> Deferred. Nothing to build: curl 8.24.0 has no SASL NTLM and Curl removed it on purpose (ADR-1641, ADR-1643). BL-7465 matrix: all 320 rows that differ from the official 8.24.0 pass --ntlm (exit 2 there, the HTTP-only extension accepts it here); rows where a server offers NTLM match. Revisit only if Stewart asks for SASL NTLM as an extension; ADR-1641 says mail gets none.
