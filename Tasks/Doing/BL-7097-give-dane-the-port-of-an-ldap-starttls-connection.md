---
id: BL-7097
title: Give --dane the port of an ldap:// StartTLS connection
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapStartTls.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7097 — Give --dane the port of an ldap:// StartTLS connection

## Goal

`--dane` can check an `ldap://` connection secured with StartTLS on its real port instead of refusing it as unknown.

## Context

Found while working on BL-7062, by reading only; not measured. `LdapStartTls.HandshakeAsync` gives the TLS provider a new `KeptOpenConnection` around the plaintext connection. The checks look the port up by connection (`CertificateCheckHooks.PortOf`, ADR-1141), so they find none, and `DaneCheckHook` refuses with "the port of the connection ... is unknown". It fails closed, so this is a feature that does not work, not a skipped check.

## Acceptance criteria

- [ ] A test shows a check on an `ldap://` `--ssl-reqd` transfer being given the URL's port, or Notes show it already is.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

None yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 29657448 efc6e1b7.
