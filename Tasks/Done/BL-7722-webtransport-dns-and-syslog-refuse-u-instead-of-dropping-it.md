---
id: BL-7722
title: webtransport, dns and syslog refuse -u instead of dropping it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport, Extended/Protocols/DnsQuery, Extended/Protocols/Syslog]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7722 — webtransport, dns and syslog refuse -u instead of dropping it

## Goal

`webtransport`, `dns` and `syslog` URLs refuse `-u` and `--oauth2-bearer` with exit 4 where they cannot send them.

## Context

Found while fixing BL-7717 (EXT-351), the same fault in `coap` (ADR-2056). No source file of these libraries reads `ITransferContext.Credentials` or `HttpRequestOptions.BearerToken` except to pass them on. Read from the code, not measured. Consider a `RequestOptions` member, so that `UnderstoodRequestOptionRefusal` refuses it for every scheme that does not declare it.

## Acceptance criteria

- [x] `-u user:password` on each scheme is exit 4 before anything is connected, or is sent where the protocol has a field for it.
- [x] Focused unit tests pin each scheme.

## Notes

Commit 7061791135, ADR-2058. `dns` dropped `-u` and `--oauth2-bearer`; both are now exit 4. Two premises did not hold: `webtransport` already sends both as `authorization` on its CONNECT (now pinned), and `syslog` already refused `-u` with exit 4, but dropped the token.

`RequestOptions` gained `Credentials` and `BearerToken`, so composition refuses what a scheme does not declare. That also makes `amqp`, `amqp1`, `grpc`, `memcached`, `nats`, `redis`, `smb`, `stomp` and `xmpp` refuse the token they dropped. `mqtt5` and `mqtt5s` still drop it (BL-7725).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: b4f999b6 b33bb5f4.
- 2027-01-01: Doing -> Done. CI run 53235487176 passed
