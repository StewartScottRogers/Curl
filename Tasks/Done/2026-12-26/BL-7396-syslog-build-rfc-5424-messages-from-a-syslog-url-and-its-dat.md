---
id: BL-7396
title: Syslog: build RFC 5424 messages from a syslog URL and its data
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Message, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Url, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Curl.Extended.Protocol.Syslog.UnitLibrary.csproj, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Message, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Url, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Curl.Extended.Protocol.Syslog.UnitTests.csproj, Curl.slnx]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7396 — Syslog: build RFC 5424 messages from a syslog URL and its data

## Goal

A new library turns a syslog URL and the text to send into the exact RFC 5424 messages the spec lists.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

Adds the project pair and its one line in `Curl.slnx`. No network and no registration yet. Inject `TimeProvider` for the timestamp, and the computer's host name for HOSTNAME. The text is sent as given, with no byte order mark.

## Acceptance criteria

- [x] Unit tests pin the message bytes of cases S1 to S6 and their lengths.
- [x] Every query key of the spec is read and percent-decoded, with its default when absent; names and numbers both work for `facility` and `severity`.
- [x] An unknown key, a key given twice, a value RFC 5424 does not allow (length, characters, timestamp form, structured data) and a path other than `/` are each refused with exit 3; cases C1 and C2 are among the tests.
- [x] Upload data is split into one message per line: LF and CRLF endings are dropped, empty lines skipped, a last line without an ending kept, and the whole upload is never held in memory.
- [x] An ADR marked "Decided by Claude under Stewart's delegation" records what the spec leaves open, such as what is sent when the computer's host name is one RFC 5424 does not allow.
- [x] The changed libraries meet the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

Built in `Extended/Protocols/Syslog` (commit "feat(syslog): BL-7396 ..."), not registered and with no network: `Url/SyslogUrl.Read` gives host, port and header; `Message/SyslogMessageBuilder.Build` one message; `Message/SyslogUploadLineReader` the lines of an upload. What the spec leaves open is ADR-1971, a 1 MiB limit on one `-T` line among it. 127 unit tests; gates 100/100, no failing member.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 74b4e92b 180eeb93 a9918a57 7112caca 6f870c78 478f867b 3d836d5e.
- 2026-12-26: Doing -> Done. CI run 52015771372 passed
