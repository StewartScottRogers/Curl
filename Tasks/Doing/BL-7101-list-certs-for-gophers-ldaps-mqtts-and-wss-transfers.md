---
id: BL-7101
title: List %{certs} for gophers://, ldaps://, mqtts:// and wss:// transfers
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Gopher, Original/Protocols/Ldap, Original/Protocols/Mqtt, Original/Protocols/Ws]
requirement: none
created: 2026-12-22
completed:
---
# BL-7101 — List %{certs} for gophers://, ldaps://, mqtts:// and wss:// transfers

## Goal

`%{certs}` and `%{num_certs}` list the server's certificates for `gophers://`, `ldaps://` and `ldap://` with StartTLS, `mqtts://` and `wss://`, as curl 8.24.0 does.

## Context

Found while fixing STD-529 (BL-7000, ADR-1713). Read in the code, not measured: none of these handlers sets `TransferReport.PeerCertificates`. Measure curl 8.24.0 first, then follow ADR-1713 (refused certificates included).

## Acceptance criteria

- [ ] A focused unit test in each changed handler's `.UnitTests` project pins the certificates a successful and a refused handshake report, matching what curl 8.24.0 was measured to print.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c117838c.
