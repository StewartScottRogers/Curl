---
id: BL-7398
title: Syslog: send syslogs:// messages over TLS
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7397]
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Client, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Transport/Tls, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Transport/Tls, Documentation/Protocols.md, README.md]
requirement: none
created: 2026-12-25
completed:
---
# BL-7398 — Syslog: send syslogs:// messages over TLS

## Goal

`curl -d hello syslogs://host/` sends the same framed messages over TLS, on port 6514.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

RFC 5425. The TLS options (`-k`, `--cacert`, `--cert`, `--key`) come from the shared TLS provider, as for `dns://` over TLS.

## Acceptance criteria

- [ ] `syslogs://` uses TLS on port 6514 by default, and `--syslog-transport` does not change it.
- [ ] `close_notify` is sent after the last message and before the connection closes; a test proves the order.
- [ ] A certificate that is not trusted is exit 60 with nothing sent (case C4); `-k` and `--cacert` make it work, and a client certificate is presented when the server asks for one.
- [ ] Cases S1 to S6 give the same bytes inside TLS as over TCP.
- [ ] Help, `--ai-help`, `Documentation/Protocols.md` and `README.md` name `syslogs`.
- [ ] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 9a3da5fb 921f6a2f 74f8f332 9acd59e5 b1823af2 162f8b9f 5b435bc9.
