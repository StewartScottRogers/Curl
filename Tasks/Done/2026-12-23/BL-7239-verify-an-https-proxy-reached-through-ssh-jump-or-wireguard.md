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
completed: 2026-12-23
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

- [x] Both rows of the table give the same result with a tunnel as without one, for `--ssh-jump` and `--wireguard`.
- [x] A focused unit test pins each corrected behaviour, platform-neutral, without `TestCategory=Integration`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in dec54ed772 (ADR-1827). Cause: the connector handed an `https://` proxy the origin's TLS provider. `ForwardProxyAwareTlsProvider` now gives it the one built from the `--proxy-*` options; `--named-pipe` and `--vsock` use it too.
- Measured, preview.30 -> now, the same for `--ssh-jump` and `--wireguard`: `--proxy-cacert ca.pem` exit 60 -> 200; `-k` 200 -> exit 60; `--proxy-insecure` exit 60 -> 200. Each now equals the run without a tunnel.
- End to end on Windows, against loopback servers, an SSH server and a WireGuard peer built from the test code, rerun after the rebase. Not run on Linux.
- Gates: every member this task changed is at 100% line and branch coverage, complexity at most 10, CRAP at most 30. Measured in the Curl.Console, Curl.Engine, Curl.Networking, NamedPipe and VirtualMachineSocket libraries.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a0ffcc8b.
- 2026-12-23: Doing -> Backlog. Put each acceptance criterion on its own line; text unchanged, then reclaimed.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8b523dcd 444116a5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
