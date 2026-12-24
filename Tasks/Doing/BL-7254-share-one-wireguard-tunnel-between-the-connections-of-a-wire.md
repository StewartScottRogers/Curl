---
id: BL-7254
title: Share one WireGuard tunnel between the connections of a --wireguard run
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel]
requirement: none
created: 2026-12-23
completed:
---
# BL-7254 — Share one WireGuard tunnel between the connections of a --wireguard run

## Goal

The connections of one `--wireguard` run use one handshake and one session with the peer.

## Context

Found in BL-7238 and BL-7240. Measured on 2026-12-23 on Windows against a loopback peer: every connection makes its own handshake with the same key. One `ftp://` passive download made 2, and one `--dane 1.1.1.1 https://ripe.net/` made 17.

Only read, not measured: a real peer keeps one endpoint and one current session per key, so a later handshake should displace the earlier one and may stall the first connection (FTP data beside control, a DANE lookup during the connect, `-Z`). The loopback peer keeps a session per UDP endpoint, so it hides this. Measure against a real WireGuard peer first.

## Acceptance criteria

- [ ] A passive FTP download, a `--dane` transfer and a `-Z` run each make one handshake with the peer, apart from rekeying.
- [ ] The same runs finish against a real WireGuard peer.
- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: be558391 716fde98 444116a5 c271975f.
