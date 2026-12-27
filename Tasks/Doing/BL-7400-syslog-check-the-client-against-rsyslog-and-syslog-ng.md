---
id: BL-7400
title: Syslog: check the client against rsyslog and syslog-ng
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7398]
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/RealCollectors]
requirement: none
created: 2026-12-25
completed:
---
# BL-7400 — Syslog: check the client against rsyslog and syslog-ng

## Goal

It is measured that rsyslog and syslog-ng accept what Curl sends, over all three carriers.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

Run both collectors in containers on this computer only, with a throwaway certificate made for the run. A fault this finds is fixed here with a focused unit test, or filed as a task of its own.

## Acceptance criteria

- [ ] rsyslog and syslog-ng, with their versions in the Notes, each receive S1 to S6 over UDP, TCP and TLS, and every field they parse matches the spec.
- [ ] The commands and collector settings are in the Notes, so the measurement can be repeated.
- [ ] Each fault found is fixed with a focused unit test or has a task.
- [ ] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 62915e67 7b3baef2 13854145 162f8b9f 5b435bc9.
