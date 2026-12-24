---
id: BL-7266
title: Try the next resolved address when --dns-over-quic finds a port closed, on Linux too
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverQuic, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitTests/DnsOverQuic, Transfer/Networking/Curl.Networking.UnitLibrary/Curl.Networking.UnitLibrary.csproj]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7266 — Try the next resolved address when --dns-over-quic finds a port closed, on Linux too

## Goal

`--dns-over-quic` asks the server at its next resolved address when the first one's UDP port is closed, on Windows, Linux and macOS.

## Context

Found while fixing BL-7179 (EXT-279), by reading, not measured: `DnsOverQuicResolver` has its own connect code, which opens one channel, never calls `ConnectToServer` and never walks the addresses. So a closed port should end as exit 6 at once on Windows and after the 10-second handshake timeout on Linux. `DnsQuicTransport.HandshakeAtAnAddressAsync` shows the walk with `DatagramAddressWalk`. Lane 1 met an address fallback fault here while checking BL-7165.

## Acceptance criteria

- [x] A unit test in `Curl.Extension.EncryptedDns.UnitTests` shows the second address answering after the first refuses, both when the refusal reaches any socket and when it reaches only a connected one; the changed library stays inside the four quality gates.

## Notes

- 2026-12-23, lane 1. Cause: the resolver never connected its channel and kept the connector's platform default, which does not move on from a refusal on Windows. It now connects before the handshake, and the hook's connector always moves to the next address (ADR-1860). The walk is `UdpDatagramConnector`'s own; `DatagramAddressWalk` belongs to another extension, which this one may not reference. `Curl.Networking` lets the two EncryptedDns assemblies see its internal channel opener, so the unit test runs the real fallback.
- `DnsOverQuicServerAddressFallbackTests` (two rows: refusal to any socket, and only to a connected one) failed 2 of 2 with both halves of the fix removed and passes with them. EncryptedDns 151, Extended conformance 1751 (1 skipped), Composition 90 passed; 0 failing members in EncryptedDns; format clean for the files changed (`dotnet format` reports missing final newlines in three Networking `.cs` files this task did not touch).
- Acceptance, Windows, built curl: `msquic` answers on `::1` even when told to listen on `127.0.0.1`, so a UDP relay bound to `127.0.0.1` only stood in front of the server, leaving the port closed on `::1`. `-sS --cacert ca.pem --ssl-no-revoke --dns-over-quic localhost:18653 http://a.test:18651/` and the same with `-k` alone printed the page, exit 0; `--dns-over-quic [::1]:18653` gave exit 6.
- Acceptance, Linux (the published `linux-x64` curl in a `dotnet/runtime:10.0` container sharing the network of a `curlreview/routedns:1` DoQ server listening on `127.0.0.1` only): `--cacert ca.pem --dns-over-quic localhost:8853` and `-k --dns-over-quic localhost:8853` printed the page, exit 0. Before the fix both gave exit 6.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c8e3ef6c.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
