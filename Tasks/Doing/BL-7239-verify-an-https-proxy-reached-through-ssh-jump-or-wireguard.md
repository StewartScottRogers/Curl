---
id: BL-7239
title: Verify an https:// proxy reached through --ssh-jump or --wireguard with the --proxy-* TLS options
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/NamedPipeConnector.cs, Extended/Features/VirtualMachineSocket/Curl.Extension.VirtualMachineSocket.UnitLibrary/VirtualMachineSocketConnector.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ForwardProxyAwareTlsProvider.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CurlTransports.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlEngine.cs, Hosts/Curl/Curl.Console/CurlComposition.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7239 — Verify an https:// proxy reached through --ssh-jump or --wireguard with the --proxy-* TLS options

## Goal

An `https://` proxy's certificate is judged by `--proxy-cacert`, `--proxy-insecure` and the other `--proxy-*` options under a tunnel, as it is without one.

## Context

Found in BL-7160. Measured on 2026-12-23 on Windows with the fixed build and loopback servers; the released preview.30 does the same. With `-x https://localhost:P http://127.0.0.1:Q/` and a proxy certificate from a private CA:

| Options | Without a tunnel | With `--ssh-jump` |
| --- | --- | --- |
| `--proxy-cacert ca.pem` | 200 | exit 60 |
| `-k` | exit 60 | 200 |

So `-k`, meant for the origin, turns off the proxy's certificate check. The connector authenticates the proxy with the origin's TLS settings. `--wireguard` uses the same call; only read, not measured.

## Acceptance criteria

- [ ] Both rows of the table give the same result with a tunnel as without one, for `--ssh-jump` and `--wireguard`.- [ ] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a0ffcc8b.
