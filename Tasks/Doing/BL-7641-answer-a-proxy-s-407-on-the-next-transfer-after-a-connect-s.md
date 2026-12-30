---
id: BL-7641
title: Answer a proxy's 407 on the next transfer after a CONNECT's reconnect failed, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7641 — Answer a proxy's 407 on the next transfer after a CONNECT's reconnect failed, as curl does

## Goal

When a CONNECT's answer to a 407 cannot be sent because connecting again fails, the next transfer's first CONNECT answers that 407, as curl does.

## Context

Found in BL-7609. Measured with curl 8.24.0 on Windows and Linux: `-p --proxy-digest -U u:p --retry 1 --retry-all-errors`, a 407 (nonce `aaa`,
`Connection: close`), then the reconnect refused. curl's retry sends its first CONNECT with `nonce="aaa", nc=00000001`. Curl's retry sends a CONNECT
without `Proxy-Authorization` and answers the new 407. BL-7622 does this for a forwarded request; `ConnectTarget.ProxyChallengesKept` (BL-7609)
is how a CONNECT is given kept challenges, and `ConnectResult.ProxyRefusingChallenges` carries only those of a 407 that ended the tunnel.

## Acceptance criteria

- [ ] For that exchange Curl's nonce and count are curl 8.24.0's, on Windows and on Linux, with `--proxy-digest` and `--proxy-anyauth`.
- [ ] Unit tests pin it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 94170bfa 5703cfaf c271975f.
