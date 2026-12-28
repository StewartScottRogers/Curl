---
id: BL-7255
title: Offer HTTP/2 to an https:// proxy under --ssh-jump and --wireguard when --proxy-http2 is given
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary/SshJumpConnector.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/Tunnel/WireGuardConnector.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7255 — Offer HTTP/2 to an https:// proxy under --ssh-jump and --wireguard when --proxy-http2 is given

## Goal

`--proxy-http2` with an `https://` forward proxy behaves under a tunnel as it does without one, or is refused by name.

## Context

Found in BL-7239 by reading the code, not measured: the tunnel connectors offer the proxy no ALPN, so `--proxy-http2` would be ignored. Measure it with and without a tunnel first, and close the task if they agree.

## Acceptance criteria

- [ ] The ALPN names the proxy is offered, and the HTTP version used with it, are the same with a tunnel as without one, or the option is refused with a message that names it.
- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 994ec1c7 444116a5 c271975f.
