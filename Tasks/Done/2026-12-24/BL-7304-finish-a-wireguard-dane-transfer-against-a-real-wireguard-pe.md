---
id: BL-7304
title: Finish a --wireguard --dane transfer against a real WireGuard peer that carries UDP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7304 — Finish a --wireguard --dane transfer against a real WireGuard peer that carries UDP

## Goal

A `--wireguard <conf> --dane <resolver> https://` transfer is shown to finish against a real WireGuard peer.

## Context

BL-7254 made the connections to one peer share one tunnel (ADR-1862). Against wireproxy 1.1.3 the `--dane` run makes one handshake, but ends with exit 60: the TLSA lookup starts over UDP, and wireproxy forwards only TCP out of its tunnel. The peer for this task needs UDP too, such as a Linux kernel WireGuard interface or wireguard-go with a UDP listener inside. A kernel interface adds a network adapter, which lane 1 was told not to do on 2026-12-24.

The unit test `OpenAsync_AUdpLookupBesideATcpConnection_UsesTheConnectionsTunnel` already pins a UDP lookup beside a TCP connection in one tunnel.

## Acceptance criteria

- [x] The run exits 0 against such a peer, with a signed TLSA record that matches the server's certificate, and the peer reports one handshake.
- [x] Any defect the run shows is fixed, with a focused unit test in `Curl.Extension.WireGuard.UnitTests`.

## Notes

Measured under BL-7254 on 2026-12-24 against mitmproxy 12.3.1's WireGuard server, which carries UDP: exit 0, one
handshake, a signed TLSA record that matches the certificate, and no defect in the WireGuard extension. The build
trusted the local DNS server's root key; BL-7254's Notes have the details. Nothing is left to do here, so this task can
be closed. The handshake was counted by a relay in front of the peer, not reported by the peer itself.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 8d999779 e3da2694.
- 2026-12-24: Doing -> Done. Shown by the BL-7254 run against mitmproxy 12.3.1: exit 0, one handshake counted by a relay, no defect found; no code of its own.
