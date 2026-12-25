---
id: BL-7220
title: Do not speed-check the CONNECT and SOCKS handshakes under -Y
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.SocksTunnel.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7220 — Do not speed-check the CONNECT and SOCKS handshakes under -Y

## Goal

-Y/-y does not end a transfer while it is still waiting for a proxy to open the tunnel, as curl does not.

## Context

Found by BL-7055. Measured 2026-12-23 on Windows, curl 8.24.0, `-Y 100 -y 2` against a silent proxy that closes after 9 s: `-x socks5h://... http://h.invalid/t` exit 97 `Failed to receive SOCKS response, proxy closed connection`, and `-x http://... mqtt://h.invalid/t` exit 56 `Proxy CONNECT aborted`. Curl ends the SOCKS case with exit 28 after about 3 s. A forward proxy (`http://` through `-x http://`) is speed-checked by both, exit 28.

## Acceptance criteria

- [ ] The SOCKS case and a CONNECT case end as curl's do, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 9d7e35cb 9d90c317.
