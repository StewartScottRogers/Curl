---
id: BL-6469
title: Route coap, coaps, dns over UDP and QUIC, and webtransport through a SOCKS5 -x proxy with UDP ASSOCIATE (RFC 1928 section 7) instead of refusing them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6460]
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/DnsQueryTransportSelection.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs, Transfer/Networking]
requirement: none
created: 2026-12-05
completed:
---
# BL-6469 — Route coap, coaps, dns over UDP and QUIC, and webtransport through a SOCKS5 -x proxy with UDP ASSOCIATE (RFC 1928 section 7) instead of refusing them

## Goal

`curl -x socks5://proxy:port coap://host/`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` send their datagrams through the SOCKS5 proxy with UDP ASSOCIATE (RFC 1928 section 7), instead of the exit 97 refusal BL-6460 put in place.

## Context

BL-6460 (EXT-153) stopped these UDP-based extended protocols from bypassing `-x` / `ALL_PROXY`: coap, coaps, webtransport and `--dns-transport quic` now fail with exit 97 when a proxy is selected and `--masque` is not given, and a default UDP `dns://` query goes over TCP through the proxy's tunnel. ADR-1546 records that as the interim decision; the standing rule is a complete reimplementation, so a SOCKS5 proxy should carry the datagrams. BL-6468 does the same for HTTP proxies with CONNECT-UDP.

Where to start: the SOCKS5 handshake lives in `Transfer/Networking/Curl.Networking.UnitLibrary` (the TCP connector's tunnel). UDP ASSOCIATE needs a TCP control connection held open for the association's life and a datagram channel that wraps each datagram in the RFC 1928 section 7 header (RSV, FRAG 0, ATYP, DST.ADDR, DST.PORT) to the relay address the proxy returns, exposed as an `IProxyDatagramConnector`, which the three handlers already accept. `socks5h://` hands the proxy the host name. SOCKS4 has no UDP; it stays refused. Test against RFC 1928, not against real curl (extended protocols, ADR-0999).

## Acceptance criteria

- [ ] With an in-process SOCKS5 stand-in as `-x socks5://127.0.0.1:<port>`, `coap://` and a UDP `dns://` query complete through a UDP ASSOCIATE relay with exit 0, and no datagram reaches the target directly.
- [ ] `socks5h://` sends the target's host name in DST.ADDR (ATYP 3) and resolves nothing locally.
- [ ] `-x socks4://` keeps BL-6460's exit 97 refusal for these schemes; ADR-1546 is updated (or superseded) to say what now goes through the proxy.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins the routing, platform-neutral, and the four quality gates hold.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: c9d32ae4 5aa0c1c4 a70ea3fc ff8eb9ba efc6e1b7.
