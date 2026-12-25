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
completed: 2026-12-23
---
# BL-7101 — List %{certs} for gophers://, ldaps://, mqtts:// and wss:// transfers

## Goal

`%{certs}` and `%{num_certs}` list the server's certificates for `gophers://`, `ldaps://` and `ldap://` with StartTLS, `mqtts://` and `wss://`, as curl 8.24.0 does.

## Context

Found while fixing STD-529 (BL-7000, ADR-1713). Read in the code, not measured: none of these handlers sets `TransferReport.PeerCertificates`. Measure curl 8.24.0 first, then follow ADR-1713 (refused certificates included).

## Acceptance criteria

- [x] A focused unit test in each changed handler's `.UnitTests` project pins the certificates a successful and a refused handshake report, matching what curl 8.24.0 was measured to print.

## Notes

Session lane 4, 2026-12-23: the four handlers report `TransferReport.PeerCertificates` (commit `fix(protocols): BL-7101`), following ADR-1713: after any handshake the transfer made, whatever ends it, and after one refused once made where the connect or the StartTLS handshake carries the certificates. Measured with curl 8.24.0 (Windows, LibreSSL) against a throwaway certificate: `-k` gives `num_certs` 1 for `gophers` (exit 56), `wss` (22), `mqtts` (8) and `ldaps` (38); without `-k` the chain is refused inside the handshake and it is 0. `ldap --ssl-reqd` fails there with exit 4 before any handshake, so StartTLS (OpenLDAP build) is pinned by unit tests only, not measured.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c117838c.
- 2026-12-23: Doing -> Done. CI run 51381556288 passed
