---
id: BL-7531
title: Keep the proxy credential for the FTP data connection's CONNECT through an HTTP/2 proxy
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7531 — Keep the proxy credential for the FTP data connection's CONNECT through an HTTP/2 proxy

## Goal

FTP through an HTTP/2 proxy (`--proxy-http2`) that asks for credentials sends them on the data connection's first CONNECT, as curl 8.24.0 does.

## Context

BL-7509 did this for the HTTP/1.x tunnel: `TcpConnector.HttpProxyTunnel.cs` sets `ConnectResult.ProxyAuthorizationSent`. The HTTP/2 tunnel path does not set it. curl's behaviour with an HTTP/2 proxy is not measured yet; measure it first against a proxy on this computer.

## Acceptance criteria

- [x] With `--proxy-http2` and a proxy that asks for Basic or Digest, the CONNECT requests the proxy receives equal curl 8.24.0's, pinned by a unit test in the Networking `.UnitTests` project.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured with curl 8.24.0 on Linux against an HTTP/2 proxy on this computer (Basic, anyauth, Digest, stale, Basic asked twice): Curl's CONNECT requests already equal curl's. Basic goes with every CONNECT at once; curl does not answer a 407 over HTTP/2 (exit 7), so no Digest value exists to keep. No product change; a unit test pins it.
- curl's `-v` lines for the tunnel differ from Curl's (BL-7543).

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 60b08b63 c271975f.
- 2026-12-28: Doing -> Done. CI run 52313853732 passed
