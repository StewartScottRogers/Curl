---
id: BL-7342
title: Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/InfoLineStoppingTransferEvents.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7342 — Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused

## Goal

`curl --http3 -m` against `localhost`, UDP silent and TCP refused, fails with the message curl 8.24.0 prints.

## Context

Measured twice on Windows, 2026-12-24, with `curl -sS -v -k --http3 -m 4 https://localhost:PORT/`: curl 8.24.0 ends with `curl: (28) Connection timed out after 4000 milliseconds`; Curl with `Failed to connect to localhost:PORT after N ms: Could not connect to server`. For `127.0.0.1` both print the `Failed to connect to` message. Start in `HttpProtocolHandler.QuicRacing.cs` (`AfterQuicFailed`).

## Acceptance criteria

- [ ] Measured again with curl 8.24.0, for a name with two addresses and for an IP address, on Windows and Linux.
- [x] A unit test pins each message.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 5). curl 8.24.0 on Windows, UDP silent, TCP refused. `localhost` (`::1`, `127.0.0.1`): QUIC tries `127.0.0.1` after TCP's `Failed to connect to` line, and the error is QUIC's (`-m 4`: `Connection timed out after N milliseconds`; `--connect-timeout 3`: `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`; same with `--happy-eyeballs-timeout-ms` 10, 30, 200, 1000). `127.0.0.1` and `[::1]`: TCP's `Failed to connect to` message, both limits.
- Rule taken (inferred from those runs, not read in curl's source): an address tried after a `Failed to connect to` line drops that attempt's message. No ADR needed; it refines ADR-1852's rule. `InfoLineStoppingTransferEvents.ReportedTryingAfterFailedToConnect` notes it.
- Built native Curl after the last code change: the same order of `Trying` lines and the same messages as 8.24.0 for both hosts and both limits. The first run under `dotnet run` (JIT) started TCP after QUIC's second address, and so kept TCP's message.
- Linux: no curl 8.24.0 for Linux is on this computer, so the first box is left unticked. Upstream curl 8.21.0 in WSL, two addresses by `--resolve two.test:P:127.0.0.1,127.0.0.2`: it tries both over QUIC before TCP, and the message is TCP's for the name and for `127.0.0.1`; a Linux build of Curl (linux-x64, JIT) prints the same messages and `Trying` order.

Gates: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` 0 failing members. Abstractions: the changed members of `InfoLineStoppingTransferEvents` are at 100% line and branch, complexity at most 4, from its own unit tests; the whole-library run was stopped after about 50 minutes and not repeated.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 4123280e a32d373e c271975f.
