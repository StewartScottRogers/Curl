---
id: BL-7254
title: Share one WireGuard tunnel between the connections of a --wireguard run
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WireGuard]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7254 — Share one WireGuard tunnel between the connections of a --wireguard run

## Goal

The connections of one `--wireguard` run use one handshake and one session with the peer.

## Context

Found in BL-7238 and BL-7240. Measured on 2026-12-23 on Windows against a loopback peer: every connection makes its own handshake with the same key. One `ftp://` passive download made 2, and one `--dane 1.1.1.1 https://ripe.net/` made 17.

Only read, not measured: a real peer keeps one endpoint and one current session per key, so a later handshake should displace the earlier one and may stall the first connection (FTP data beside control, a DANE lookup during the connect, `-Z`). The loopback peer keeps a session per UDP endpoint, so it hides this. Measure against a real WireGuard peer first.

## Acceptance criteria

- [x] A passive FTP download, a `--dane` transfer and a `-Z` run each make one handshake with the peer, apart from rekeying.
- [x] The same runs finish against a real WireGuard peer.
- [x] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by the commit `fix(wireguard): BL-7254` (ADR-1862). Cause: `WireGuardConnector` and `WireGuardDatagramConnector`
opened a UDP socket and ran a handshake for every connection, and a peer keeps one session for a public key.

Measured on 2026-12-24 on Windows with the built curl against wireproxy 1.1.3 (wireguard-go):

| Run | Before | After |
|---|---|---|
| Passive `ftp://` download | 2 handshakes, stalled, exit 28 at `-m 40` | 1 handshake, exit 0, 2.7 s |
| `-Z` | 4 downloads: 4 handshakes, 13.4 s | 8 downloads: 1 handshake, 5.9 s |
| `https://` and `http://` by name | not measured | 1 handshake, exit 0 |
| `--dane` | not measured | 1 handshake, exit 60 |

That `--dane` run cannot finish: curl's TLSA lookup starts over UDP, and wireproxy forwards only TCP out of its tunnel.

Measured again on 2026-12-24 against a peer that carries UDP: the user-space WireGuard server of mitmproxy 12.3.1
(`--mode wireguard`), in a container on this computer. Behind it were nginx, pyftpdlib and Knot DNS 3.6.2. A relay in
front of the peer counted the handshake initiations:

| Run | Handshakes | Result |
|---|---|---|
| Passive `ftp://` download | 1 | exit 0, 1.1 s |
| `-Z`, 8 downloads of 3 MB | 1 | exit 0, 8 s |
| `--dane` over `https://` | 1 | exit 0, 2.3 s |

The `--dane` run used a scratch build with one change, never committed: the local DNS server's own root key was added to
`RootTrustAnchors`, because no public DNS was used. The build without that key refused the same run with exit 60
(bogus), as it should. The DNS server received 5 UDP datagrams in a `--dane` run.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: be558391 716fde98 444116a5 c271975f.
- 2026-12-24: Doing -> Done. CI run 51576185428 passed
