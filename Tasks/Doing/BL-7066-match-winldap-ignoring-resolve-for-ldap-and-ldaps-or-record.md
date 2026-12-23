---
id: BL-7066
title: Match WinLDAP ignoring --resolve for ldap:// and ldaps://, or record it as a curl defect
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7066 — Match WinLDAP ignoring --resolve for ldap:// and ldaps://, or record it as a curl defect

## Goal

Curl's answer to `--resolve` on a Windows LDAP URL is decided and recorded.

## Context

Left over from BL-6973 (STD-517). With `--resolve zz.example:P:127.0.0.1`, the Windows curl builds exit 38 because WinLDAP resolves the name itself; Curl honours `--resolve` and exits 0. The review says plain `ldap://` behaves the same; re-measure that. Decide under ADR-1611 whether this is a plain curl defect, which goes in `Documentation/Known-Upstream-Curl-Defects.md`, or behaviour to match.

## Acceptance criteria

- [ ] Either a test pins exit 38 for the case on Windows, or the known-defects document states the difference with both measurements.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: fd734bdd c271975f efc6e1b7.
