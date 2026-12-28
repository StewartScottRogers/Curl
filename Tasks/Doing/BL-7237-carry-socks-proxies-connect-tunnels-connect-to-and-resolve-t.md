---
id: BL-7237
title: Carry SOCKS proxies, CONNECT tunnels, --connect-to and --resolve through --ssh-jump and --wireguard
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpConnector.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel/WireGuardConnector.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7237 — Carry SOCKS proxies, CONNECT tunnels, --connect-to and --resolve through --ssh-jump and --wireguard

## Goal

A proxy, `--connect-to` or `--resolve` given with `--ssh-jump` or `--wireguard` works inside the tunnel, or is refused by name.

## Context

BL-7159 refuses a SOCKS proxy and a CONNECT tunnel under both options (ADR-1814): exit 7, or exit 2 for `--preproxy`. A plain `http://` transfer through an `http://` proxy does go through the tunnel. Reaching the other proxies through the tunnel is the fuller answer.

Measured on 2026-12-23 on Windows with the fixed build and loopback servers; the released preview.30 does the same. `--ssh-jump` with `--connect-to nosuch.invalid:80:127.0.0.1:P http://nosuch.invalid/` asks the jump host for `nosuch.invalid:80` and exits 7: the option is ignored without a word. Nothing goes outside the tunnel. `--resolve` and the WireGuard half are from EXT-267, not measured here.

## Acceptance criteria

- [ ] A SOCKS proxy and a CONNECT tunnel are reached through the tunnel, and the target through them; the proxy's log shows the request.
- [x] `--connect-to` and `--resolve` change the address asked of the tunnel, or are refused with a message that names them.
- [x] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 57891ae8b7 and 33450ec21a (ADR-2027). Cause: both tunnel connectors refused a proxy and dialled the URL's own host, so `--connect-to` and `--resolve` were ignored. A new `ConnectTarget.OpenFirstHop` lets curl's connector run the proxy exchange over the tunnel; `TunnelRouting` applies the two options.
- Refused with exit 4, naming the proxy: a Unix domain socket proxy, SOCKS4 or SOCKS5 with a host name, HTTP/3 through a proxy. `--preproxy` stays exit 2.
- Criterion 1 unticked: the tests use an in-memory jump host and a stand-in connector. No real jump host, WireGuard peer or proxy log was measured.
- CI passed whole before the last rebase brought in other areas; their tests and these libraries' passed after it.

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c7c51c91 3b183577 444116a5 c271975f.
