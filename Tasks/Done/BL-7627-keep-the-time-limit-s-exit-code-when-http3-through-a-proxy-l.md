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
completed: 2026-12-30
---
# BL-7627 — Keep the time limit's exit code when --http3 through a proxy loses its TCP tunnel to one

## Goal

`--http3` through a proxy, where the CONNECT-UDP tunnel is refused or broken and a time limit ends the TCP one, ends with the exit code and `%{num_connects}` that curl 8.24.0 gives.

## Context

A pre-release review found this fault from BL-7603, and it holds v1.0.1. `ConnectResult.WithFirstAttempt` always replaces the TCP attempt's exit code with the QUIC attempt's. With `curl --http3 -m 3 -x http://proxy https://host/`, the proxy answering CONNECT-UDP with 403 and then stalling on CONNECT (or the TLS handshake inside it), Curl gives exit 7 with `Connection timed out after ...`; v1.0.0 gave 28 (`-f`: 22; reset UDP tunnel: 56). `%{num_connects}` (`HttpProtocolHandler.Connecting.cs`, `ReachedAPeer` tests for 28) is also derived from the replaced code.

## Acceptance criteria

- [x] curl 8.24.0 is measured on the stalled-CONNECT and stalled-handshake cases with `-m 3` and with `--connect-timeout 3`, and Notes give its exit codes, messages and `%{num_connects}`.
- [x] Curl gives the same exit code and `%{num_connects}` wherever curl always gives the same one, including a proxy that accepts the first connection and stalls until `--connect-timeout` and refuses the second.
- [x] Unit tests pin them, and `Http3QuicFailsHalfWayThroughTheConnectTimeout_GivesTcpTheOtherHalf` still passes.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in the commit `fix(http): BL-7627` (ADR-2039 brought up to date); GitHub's whole CI run 52673802018 passed, quality gates included, and `dotnet format --verify-no-changes` is clean on the changed projects.

Measured by session lane 3 on 2026-12-29 with curl 8.24.0 (official Windows build; `i81b4u/byo-curl:8.24.0-2026121601` on Linux), `--http3 -k -x http://` a loopback HTTP/1.1 proxy, 8 runs of each on Windows and 10 on Linux. "refused" and "reset" are what the proxy did to CONNECT-UDP; the second word is what it did to the CONNECT.

| Case | `-m 3` (and with `-f`) | `--connect-timeout 3` | `%{num_connects}` |
| --- | --- | --- | --- |
| 403, then CONNECT stalls | 28 `Connection timed out after N ms` | 7 `Proxy CONNECT aborted due to timeout` | 2 |
| reset, then CONNECT stalls | 28 | 56 (same words) | 2 |
| 200 then reset, CONNECT stalls | 28 | Windows 56, Linux 55 | 2 |
| 403 or reset, then the TLS handshake stalls | 28 | 28 `Connection timed out after N ms` | 2 |
| both stall | 28 | 28 `Proxy CONNECT aborted due to timeout` | 2 |
| first accepted and silent, second refused | 28 | 28 | 1 |

- So curl's answer is not "always 28": `--connect-timeout` that ends the wait for the CONNECT reply leaves the QUIC code (7, 56, 55). A time limit of the transfer's own clock gives 28. Curl now does both.
- Without a proxy, a refused UDP port with a stalled TLS handshake gave 28 in curl (both platforms, both limits) and 56 in Curl; fixed by the same rule.
- Curl after the fix gave curl's exit code, `%{num_connects}` and `%{size_header}` in every case above on Windows, except where curl's own answer varies with timing (a write or a read meeting the reset, 55 or 56), which this task did not change.
## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 0cad3073 d669a1f0 ad2991ce c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
