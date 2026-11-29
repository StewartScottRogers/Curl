---
id: BL-6161
title: An unresolved tunnelling, SOCKS or QUIC destination prints none of curl's Could not resolve -v lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6153]
touches: [Curl.Networking.UnitLibrary/TcpConnector.ProxyConnect.cs, Curl.Networking.UnitLibrary/TcpConnector.SocksTunnel.cs, Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Curl.Networking.UnitLibrary/TcpConnector.Multiplexed.cs, Curl.Networking.UnitLibrary/TcpConnector.ResolveFailure.cs, Curl.Networking.UnitLibrary/Socks5Handshake.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/TcpConnectorTests.ProxyResolveFailure.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6161 — An unresolved tunnelling, SOCKS or QUIC destination prints none of curl's Could not resolve -v lines

## Goal

A CONNECT tunnel, SOCKS, CONNECT-UDP or QUIC connect whose name does not resolve writes curl 8.22.0's `-v` resolve failure lines.

## Context

Measured by BL-6153: `curl -s -v -p -x http://t.invalid:3128 http://a.test/ http://a.test/ http://a.test/` on curl 8.22.0 (Git for Windows, ucrt64) writes `Could not resolve proxy: H` twice and `Could not resolve: H:3128` for each of the first two transfers, then `Negative DNS entry`, `Could not resolve proxy: H`, `Could not resolve: H:3128`, `Could not resolve: H`. Curl writes only `closing connection #N` for the first two and `Negative DNS entry` before it for the third, for both `-p -x http://` and `-x socks5h://`.

Only the direct path calls `HostNotResolved` (`TcpConnector.ResolveFailure.cs`); `TcpConnector.ProxyConnect.cs`, `TcpConnector.UdpTunnel.cs`, `TcpConnector.Multiplexed.cs` and the SOCKS resolve in `TcpConnector.SocksTunnel.cs` use `ResolveWithFailureReasonAsync`, which drops whether the DNS cache answered, and report nothing. Measure SOCKS (proxy name and, for `socks4`/`socks5`, the target name) and `--http3` before pinning their lines.

## Acceptance criteria

- [x] A test in `Curl.Networking.UnitTests` pins the lines for the first and the third unresolved CONNECT tunnel proxy connect.
- [x] A test pins the measured lines for an unresolved SOCKS proxy name.
- [x] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured with curl 8.22.0 (Git for Windows ucrt64): unresolved SOCKS proxy names and SOCKS4/SOCKS5
  destinations (loopback proxy through `Record-CurlExchange.ps1`) write a direct connect's lines.
  HTTP/3: that build has none; curl.se 8.18.0 (ngtcp2) writes its direct lines for `--http3` and
  `--http3-only`, one set per transfer. Decisions in ADR-1513.
- Added `Socks5Handshake.cs` to `touches` (no task in Doing names it): it repeated the exit 6 message
  as a `-v` line, which curl does not.
- Follow-ups filed: BL-6166 (`--trace-config dns` says 6, not 5, for a proxy) and BL-6167 (`--http3`
  writes `Negative DNS entry` twice).
- Built binary compared with real curl: `-p -x http://`, `-x socks5://`, `-x socks4://` match line for line.
- `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary`: 0 failing members. Fast tests green.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c9e9beef 1c4e4924 93355795 3d836d5e.
- 2026-11-29: Doing -> Done. Unresolved tunnelling, SOCKS, CONNECT-UDP and QUIC names write curl's resolve failure lines (ADR-1513).
