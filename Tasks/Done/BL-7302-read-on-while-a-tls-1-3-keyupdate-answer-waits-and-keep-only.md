---
id: BL-7302
title: Read on while a TLS 1.3 KeyUpdate answer waits and keep only the newest tickets
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13RecordLayer.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7302 — Read on while a TLS 1.3 KeyUpdate answer waits and keep only the newest tickets

## Goal

A TLS 1.3 server that asks for new keys while it reads nothing cannot hang or fail a transfer, and one that sends tickets without end cannot fill memory.

## Context

Found in the review of BL-7274, which put every connection off Windows on this client. Shown by tests on 2026-12-24:

- A KeyUpdate that asks for one back is answered from inside the read, behind the write lock. While an upload waits for a server that reads nothing,
  the read waits too: neither side goes on. When the server takes no more writes, the answer's `IOException` loses data that had arrived.
- `Tls13ClientHandshake` keeps every NewSessionTicket and its session for the connection's life: 1,000 sent, 1,000 kept.

curl 8.24.0 (OpenSSL 3.5.10) does not answer a KeyUpdate during a download at all: `s_server -msg` shows none back. OpenSSL owes it until the next
write, which RFC 8446 section 4.6.3 allows ("prior to sending its next Application Data record").

## Acceptance criteria

- [x] A read goes on past a KeyUpdate request while a write is held up, and after the server takes no more writes.
- [x] The answer goes out before the next application data, once however often it was asked for.
- [x] A connection keeps a fixed number of the newest tickets and sessions, while `-v` still counts each.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: `Tls13ClientStream` answered a KeyUpdate from the read, under the write lock. `Tls13RecordLayer.OweKeyUpdate` now marks the answer owed and
  `SendAsync` sends it before the next application data, as OpenSSL does. A connection keeps the newest 16 tickets and counts them all.
- Also found and fixed there: handshake bytes were copied whole for each record while a message was incomplete, which grew with the square of its length.
- The four tests of `Tls13ClientStreamUnhelpfulServerTests` failed before the change. No ADR: this follows OpenSSL and RFC 8446 section 4.6.3.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2d610360 23cd4552 8bbb6467 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51569928160 passed
