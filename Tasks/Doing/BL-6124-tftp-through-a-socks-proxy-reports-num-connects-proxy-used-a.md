---
id: BL-6124
title: tftp through a SOCKS proxy reports num_connects, proxy_used and -v lines unlike curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6124 — tftp through a SOCKS proxy reports num_connects, proxy_used and -v lines unlike curl

## Goal

A `tftp` transfer through a SOCKS proxy reports `%{num_connects}`, `%{proxy_used}`, its
times and its `-v` lines as curl does, whether or not the proxy's name resolves.

## Context

Found while doing BL-6103 (ADR-1483). Measured on Windows with curl 8.22.0 (Schannel),
`curl -sS -v -x <proxy> tftp://127.0.0.1:1/x -w ...`:

- `socks5://nonexistent.invalid:1` (exit 5): `num_connects` 0 (Curl: 1), `proxy_used` 1
  (Curl: 0); `-v` prints `* Could not resolve proxy: nonexistent.invalid` twice,
  `* Could not resolve: nonexistent.invalid:1` and `* closing connection #0` (Curl: none).
- `socks5://127.0.0.1:1` (exit 97): `num_connects` 1 (Curl: 0), `proxy_used` 1 (Curl: 0),
  `time_namelookup`, `time_pretransfer` and `time_total` above 0 (Curl: 0); `-v` prints
  `*   Trying 127.0.0.1:1...`, `* Send failure: Socket is not connected`,
  `* Failed to send SOCKS request: Failed sending data to the peer` and
  `* closing connection #0` (Curl: none).

`ManagedEasyTransfer.NumConnectsOf` counts 1 for every `tftp:` URL with a report.

## Acceptance criteria

- [ ] Both commands above print real curl's `num_connects` and `proxy_used`.
- [ ] Both commands print real curl's `-v` lines, the debug build's warning lines aside.
- [ ] The exit 97 command reports a `time_total` above 0.
- [ ] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 799f002f d171f417 aaf8dea8 30d6daac d08bff81 3d836d5e.
