---
id: BL-6124
title: tftp through a SOCKS proxy reports num_connects, proxy_used and -v lines unlike curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Curl.Original.Protocol.Tftp.UnitLibrary/CLAUDE.md, Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] Both commands above print real curl's `num_connects` and `proxy_used`.
- [x] Both commands print real curl's `-v` lines, the debug build's warning lines aside.
- [x] The exit 97 command reports a `time_total` above 0.
- [x] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Re-measured with curl 8.22.0 (Schannel, Windows): the figures in Context hold; both exits print `%{proxy_used}` 1, `socks4` the same as `socks5`.
- Fix: `TftpProtocolHandler` reports the `-v` lines (`TftpTransferEvents.SocksProxyNotResolved`, `SocksGreetingNotSent`) and a report with `UsedProxy`, exit 97's with timings; `ManagedEasyTransfer.NumConnectsOf` counts no TFTP socket for exit 5.
- `touches` widened by `TftpTransferEvents.cs` (where the TFTP `-v` lines live) and the library's `CLAUDE.md`; no task in Doing named either file.
- No ADR: no new decision, only measured curl behaviour; ADR-1483 still holds.
- Checked: built Curl.Console output for both commands (counts and lines match), build 0 warnings, 59235 fast tests pass, Measure-CodeQuality on both libraries: 0 failing members.
- Filed: BL-6125 (unresolved host without a proxy), BL-6126 (resolve and DNS cache lines for a SOCKS proxy).

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 799f002f d171f417 aaf8dea8 30d6daac d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. tftp through a SOCKS proxy reports num_connects, proxy_used, times and -v lines as curl does
