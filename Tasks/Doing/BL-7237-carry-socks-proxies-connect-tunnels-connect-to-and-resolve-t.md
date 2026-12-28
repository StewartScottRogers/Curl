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
- [ ] `--connect-to` and `--resolve` change the address asked of the tunnel, or are refused with a message that names them.
- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c7c51c91 3b183577 444116a5 c271975f.
