---
id: BL-7399
title: Conformance: syslog and syslogs against a reference receiver
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7398]
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitLibrary/Syslog, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Syslog, Documentation/Conformance/Extended/Syslog.md, Documentation/Protocols.md]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7399 — Conformance: syslog and syslogs against a reference receiver

## Goal

The extended conformance suite runs every syslog case of the shared spec through the whole of Curl.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

The Coap folders of the same two projects are the model: a small reference receiver written from the RFCs, not from the client's own code.

## Acceptance criteria

- [x] A reference receiver reads RFC 5424 messages from UDP, TCP and TLS, written without using the syslog library.
- [x] Cases S1 to S6 pass over UDP, TCP and TLS, compared byte for byte.
- [x] Cases C1 to C4 pass, with the exit code checked and, for C1 and C2, that nothing was sent.
- [x] The tests are platform-neutral, S4's `café` included.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- `SyslogReferenceReceiver` in the conformance library reads and checks every message; `Documentation/Conformance/Extended/Syslog.md` lists S1-S6 and C1-C4. No case found a fault in curl.
- The Syslog and requirement-matrix tests also pass in Ubuntu WSL.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 0e0fd599 4695551f ab707b77 4ed3427b 162f8b9f 5b435bc9.
- 2026-12-26: Doing -> Done. CI run 52037803900 passed
