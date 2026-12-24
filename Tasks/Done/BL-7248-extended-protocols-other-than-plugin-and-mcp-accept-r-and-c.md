---
id: BL-7248
title: Extended protocols other than plugin and mcp accept -r and -C and ignore them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp0, Extended/Protocols/Amqp1, Extended/Protocols/Kafka, Extended/Protocols/Mqtt5, Extended/Protocols/Nats, Extended/Protocols/Redis, Extended/Protocols/SignalR, Extended/Protocols/SocketIo, Extended/Protocols/Stomp, Extended/Protocols/WebTransport, Extended/Protocols/Xmpp]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7248 — Extended protocols other than plugin and mcp accept -r and -C and ignore them

## Goal

No extended protocol accepts -r or -C and ignores it.

## Context

Found while fixing BL-7185. Read in the code only, not measured: a search shows no use of ResumeFrom or Range in Amqp0, Amqp1, Kafka, Mqtt5, Nats, Redis, SignalR, SocketIo, Stomp, WebTransport or Xmpp. Confirm each with the built curl first; refuse with exit 4 as HelperProtocolHandler and McpProtocolHandler do.

## Acceptance criteria

- [x] Each listed scheme either honours -r and -C or exits 4 before anything is sent.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Reproduced with the built curl against a closed loopback port. amqp1, kafka, nats, redis, signalr and stomp already
exited 4 (BL-7029, da720e4e9c, `WholeResultTransfer`, ADR-1765), and amqp does the same in the code. mqtt5 (all three
of its schemes), socketio, webtransport and xmpp still went on to connect: they now run through the same
`WholeResultTransfer`, which also holds them to `--max-filesize` (exit 63). Tests in the four libraries' own
`.UnitTests`. No new ADR: ADR-1765 is amended.
## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ab70575d 892cfaac c271975f.
- 2026-12-24: Doing -> Done. CI run 51544547340 passed
