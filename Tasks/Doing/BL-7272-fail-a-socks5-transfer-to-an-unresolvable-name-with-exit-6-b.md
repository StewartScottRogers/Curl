---
id: BL-7272
title: Fail a socks5:// transfer to an unresolvable name with exit 6 before the handshake, as curl 8.24.0 does (beside STD-558)
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-23
completed:
---
# BL-7272 — Fail a socks5:// transfer to an unresolvable name with exit 6 before the handshake, as curl 8.24.0 does (beside STD-558)

## Goal

Through a silent SOCKS5 proxy, a name that does not resolve ends as curl 8.24.0 ends it.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. Proxy: a listener that accepts and never answers. `curl -q -sS --connect-timeout 1 -x socks5://127.0.0.1:P http://x.test/` (also with `-p`). curl: at once `curl: (6) Could not resolve host: x.test`. Curl: after 1 s `curl: (28) Connection timed out after N milliseconds`. Windows and Linux alike; `socks4://` gives 6 in both. Only read: nothing; the cause was not looked for. Measure what curl sends the proxy, and what it does when the proxy answers, before changing the order.

## Acceptance criteria

- [ ] A unit test pins exit 6 and curl's message for a socks5 target that does not resolve behind a silent proxy.
- [ ] The built curl and curl 8.24.0 give the same exit code and stderr for the command above, with and without -p.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 1443b394 e2dc8c2e.
