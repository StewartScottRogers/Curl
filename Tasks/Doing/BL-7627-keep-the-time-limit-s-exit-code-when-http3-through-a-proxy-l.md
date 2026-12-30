---
id: BL-7627
title: Keep the time limit's exit code when --http3 through a proxy loses its TCP tunnel to one
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.QuicRacing.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Connecting.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3BothTunnelsBroken.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectResult.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ConnectResultFirstAttemptTests.cs, Documentation/Planning/Decisions/ADR-2039-a-broken-connect-udp-tunnel-ends-as-the-connect-it-is-part-of.md]
requirement: none
created: 2026-12-29
completed:
---
# BL-7627 — Keep the time limit's exit code when --http3 through a proxy loses its TCP tunnel to one

## Goal

`--http3` through a proxy, where the CONNECT-UDP tunnel is refused or broken and a time limit ends the TCP one, ends with the exit code and `%{num_connects}` that curl 8.24.0 gives.

## Context

A pre-release review found this fault from BL-7603, and it holds v1.0.1. `ConnectResult.WithFirstAttempt` always replaces the TCP attempt's exit code with the QUIC attempt's. With `curl --http3 -m 3 -x http://proxy https://host/`, the proxy answering CONNECT-UDP with 403 and then stalling on CONNECT (or the TLS handshake inside it), Curl gives exit 7 with `Connection timed out after ...`; v1.0.0 gave 28 (`-f`: 22; reset UDP tunnel: 56). `%{num_connects}` (`HttpProtocolHandler.Connecting.cs`, `ReachedAPeer` tests for 28) is also derived from the replaced code.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on the stalled-CONNECT and stalled-handshake cases with `-m 3` and with `--connect-timeout 3`, and Notes give its exit codes, messages and `%{num_connects}`.
- [ ] Curl gives the same exit code and `%{num_connects}` wherever curl always gives the same one, including a proxy that accepts the first connection and stalls until `--connect-timeout` and refuses the second.
- [ ] Unit tests pin them, and `Http3QuicFailsHalfWayThroughTheConnectTimeout_GivesTcpTheOtherHalf` still passes.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 0cad3073 d669a1f0 ad2991ce c271975f efc6e1b7.
