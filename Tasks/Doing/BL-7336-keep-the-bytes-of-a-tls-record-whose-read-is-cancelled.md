---
id: BL-7336
title: Keep the bytes of a TLS record whose read is cancelled
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls13RecordLayer.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7336 — Keep the bytes of a TLS record whose read is cancelled

## Goal

HTTP/3 through `--masque` with a checked certificate succeeds every time: a cancelled TLS read loses nothing.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 2, and Surl's message of the same day.
Reported, not measured here: with `--cacert` 16 of 64 runs failed with `curl: (56) QUIC: the datagram channel failed: The client sent the TLS alert UnexpectedMessage.` or a timeout; with `-k` 0 of 20.

Read in the code: `QuicConnection.ReceiveOrTimeOutAsync` cancels the pending `channel.ReceiveAsync` when a timer is due or a stream change wakes the loop, and goes on using the channel. Under `--masque` over HTTP/1.1 the channel is a TLS stream, and `Tls13RecordLayer.ReceiveAsync` holds a partly read header or body in local variables, so a cancel drops those bytes and the next read starts inside a record.

## Acceptance criteria

- [ ] A read cancelled inside a record header, and one cancelled inside a record body, are each followed by a read that returns the whole record.
- [ ] TLS 1.2 reads, and every other channel or framing layer the QUIC loop can cancel (capsules, HTTP/2 tunnels), are checked for the same loss and fixed or shown safe in Notes.
- [ ] The report's `--cacert` command succeeds in at least 100 runs in a row.
- [ ] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: cd83b398 817ffd2a 8a709575 342a5f31 24bacccb c271975f.
