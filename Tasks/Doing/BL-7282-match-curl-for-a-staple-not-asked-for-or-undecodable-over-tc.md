---
id: BL-7282
title: Match curl for a staple not asked for or undecodable over TCP and for other TLS failures over HTTP/3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7282 — Match curl for a staple not asked for or undecodable over TCP and for other TLS failures over HTTP/3

## Goal

A staple that was not asked for or cannot be decoded ends over TCP, and other TLS failures end over HTTP/3, as in curl 8.24.0.

## Context

Left unmeasured by BL-7144 (ADR-1868), which settled the staples over HTTP/3 only. Over TCP nothing was compared. Over HTTP/3 any other TLS failure Curl detects itself, such as another extension the server sends unasked, is exit 35 `The QUIC TLS handshake failed with alert ...`, a text curl does not have; both staple cases ended in exit 60 `SSL peer certificate or SSH remote key was not OK` with OpenSSL, so others may too.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows and Linux for both staples over TCP and for at least three other TLS failures over HTTP/3, and an ADR names the cases.
- [ ] Curl gives the same exit codes and messages, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 8ae854cd dff6ca0f c271975f.
