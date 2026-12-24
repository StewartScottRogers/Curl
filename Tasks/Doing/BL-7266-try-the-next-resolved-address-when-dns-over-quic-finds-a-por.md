---
id: BL-7266
title: Try the next resolved address when --dns-over-quic finds a port closed, on Linux too
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverQuic, Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitTests/DnsOverQuic]
requirement: none
created: 2026-12-23
completed:
---
# BL-7266 — Try the next resolved address when --dns-over-quic finds a port closed, on Linux too

## Goal

`--dns-over-quic` asks the server at its next resolved address when the first one's UDP port is closed, on Windows, Linux and macOS.

## Context

Found while fixing BL-7179 (EXT-279), by reading, not measured: `DnsOverQuicResolver` has its own connect code, which opens one channel, never calls `ConnectToServer` and never walks the addresses. So a closed port should end as exit 6 at once on Windows and after the 10-second handshake timeout on Linux. `DnsQuicTransport.HandshakeAtAnAddressAsync` shows the walk with `DatagramAddressWalk`. Lane 1 met an address fallback fault here while checking BL-7165.

## Acceptance criteria

- [ ] A unit test in `Curl.Extension.EncryptedDns.UnitTests` shows the second address answering after the first refuses, both when the refusal reaches any socket and when it reaches only a connected one; the changed library stays inside the four quality gates.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c8e3ef6c.
