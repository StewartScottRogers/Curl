---
id: BL-7641
title: Answer a proxy's 407 on the next transfer after a CONNECT's reconnect failed, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpRefusedProxyDigestTests.cs, Transfer/Networking/Curl.Networking.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectResult.cs, Record-CurlExchange.ps1, Documentation/Planning/Decisions/ADR-2024-every-attempt-of-one-transfer-keeps-its-handles-http-authentication.md]
requirement: none
created: 2026-12-29
completed: 2026-12-30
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

- [x] For that exchange Curl's nonce and count are curl 8.24.0's, on Windows and on Linux, with `--proxy-digest` and `--proxy-anyauth`.
- [x] Unit tests pin it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Session lane 2, 2026-12-30. Fixed in `fix(networking): BL-7641`; ADR-2024 amended (ADR-2045 not used).

Cause: a CONNECT whose answer to a 407 needed a new connection that could not be opened reported no 407, so the handle kept nothing; and
`NumberedConnectFailure` dropped the challenges from a refused dial's result.

Measured with curl 8.24.0, Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0`), `--proxy-digest` and `--proxy-anyauth`: the `--retry`
attempt's first CONNECT carries `nonce="aaa", nc=00000001`. Curl now sends the same on both (the Linux run used a framework-dependent build in
`dotnet/runtime:10.0`). The next URL's CONNECT carries no login, as BL-7628's test pins; it passes.

`Record-CurlExchange.ps1 -RefuseAfterConnection` now stops listening before it answers the last connection: before, curl's immediate reconnect
slipped into the backlog and was reset, not refused, which gave `nc=00000002` under `--proxy-digest`.

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 94170bfa 5703cfaf c271975f.
- 2026-12-30: Doing -> Done. CI run 52756603134 passed
