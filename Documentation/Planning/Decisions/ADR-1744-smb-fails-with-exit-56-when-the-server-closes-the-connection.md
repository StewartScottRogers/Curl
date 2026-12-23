# ADR-1744 — `smb` and `smbs` fail with exit 56 when the server closes the connection before a reply is whole

- **Status:** Accepted
- **Date:** 2026-12-22
- **Amends:** ADR-0200 (its "Outcomes, measured" decision to wait on a closed connection)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7032.

## Context

ADR-0200 copied curl 8.21.0, which keeps polling a connection the server has closed until
`-m` ends the transfer. Without `-m` the transfer never ends. ADR-1528 since made SMB an
extended protocol, judged against its own help, ADRs and protocol specification and not
against curl, which no longer speaks SMB. The fitness review of 2026-12-21 reported the
hang (finding EXT-249).

## Decision

A read that returns no bytes while a reply is still owed ends the transfer with exit 56,
`Failure when receiving data from the peer`, at every step of the exchange and for both
schemes. A connection that stays open and sends nothing is still waited on until `-m`.

## Why

A script can act on an exit code and cannot act on a process that never ends, and no more
bytes can arrive on a closed connection. Exit 56 is what Curl's other protocols report
for a reply cut short.
