---
id: BL-7107
title: Reach the HTTP proxy of a CONNECT-UDP tunnel through --preproxy
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverQuic/ProxySelectingDatagramConnector.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7107 — Reach the HTTP proxy of a CONNECT-UDP tunnel through --preproxy

## Goal

With `--preproxy socks5://...` and an HTTP or HTTPS `-x`, the proxy of a CONNECT-UDP tunnel is reached through the pre-proxy, as the proxy of a CONNECT tunnel is.

## Context

Found by reading while working on BL-7094 (ADR-1716), not measured: `TcpConnector.UdpTunnel.cs` resolves and dials `ProxyEndpoint` itself, while the CONNECT path (`TcpConnector.ProxyDial.cs`) dials `FirstHopTo(proxy)` and then opens the SOCKS hop. So the HTTP proxy sees the client's own address, which the pre-proxy was given to hide. It affects `--http3` through an HTTP proxy and the UDP-based extended protocols (`coap://`, `dns://`, `webtransport://`, ADR-1546). Measure first what curl does for `--http3` with both options and match it there. `--dns-over-quic` refuses this combination until then: `ProxySelectingDatagramConnector` in `Curl.Extension.EncryptedDns.UnitLibrary`, whose `isBehindPreProxy` goes once this is fixed. The SOCKS5 relay (`TcpConnector.Socks5UdpAssociation.cs`) likewise ignores `ProxyEndpoint.UnixSocketPath`: check it too.

## Acceptance criteria

- [ ] A unit test shows a CONNECT-UDP tunnel with a pre-proxy dials the pre-proxy only and asks it for the HTTP proxy, or an ADR records curl's measured behaviour that differs.
- [ ] `--dns-over-quic` behind `--preproxy` and an HTTP proxy goes through both, and ADR-1716 says so.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 1f2b4c0c 16fa59d1 c271975f efc6e1b7.
