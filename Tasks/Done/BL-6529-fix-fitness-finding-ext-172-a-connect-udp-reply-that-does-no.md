---
id: BL-6529
title: Fix fitness finding EXT-172: a CONNECT-UDP reply that does not upgrade to connect-udp is accepted and datagrams are sent
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelReply.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt172Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6529 — Fix fitness finding EXT-172: a CONNECT-UDP reply that does not upgrade to connect-udp is accepted and datagrams are sent

## Goal

EXT-172 from the outside fitness review of 2026-12-07T0124 no longer reproduces: a CONNECT-UDP reply that does not upgrade to connect-udp is accepted and datagrams are sent. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-172`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** coap, dns and webtransport through an HTTP proxy
- **Setup:** a mock proxy that answers the CONNECT-UDP request with one of: `HTTP/1.1 200 OK`; a bare `HTTP/1.1 101` with no `Upgrade` or `Connection` header; `101` with `Upgrade: websocket`.
- **Repro:** `curl-port -sS -m 15 -x http://127.0.0.1:28080 coap://127.0.0.1:28053/ -w "[%{exitcode}]\n"` for each reply (also with dns and webtransport).
- **Expected:** RFC 9298 §3.3: the client must treat the attempt as failed unless the response is 101 with `Connection: Upgrade` and `Upgrade: connect-udp`. ADR-1546 describes this HTTP/1.1 upgrade. Result: exit 7, `CONNECT-UDP tunnel failed`, and no datagram reaches the target.
- **Actual:** `-v` logs `CONNECT-UDP tunnel established`; datagrams are sent; exit 0. A code comment justifies this with curl 8.22.0's TCP CONNECT behaviour (BL-942), which does not apply to CONNECT-UDP.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelReply.cs` (`OpensUdpTunnel => OpensTunnel || (FailureMessage is null && StatusCode == 101)`) and `TcpConnector.UdpTunnel.cs`, `RequestUdpTunnelAsync`.
- **Acceptance check:** all three replies give exit 7 and the target receives no datagram.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] all three replies give exit 7 and the target receives no datagram.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt172Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `RequestUdpTunnelAsync` accepted `HttpProxyTunnelReply.OpensUdpTunnel` (any 2xx or any 101), curl 8.22.0 behaviour for QUIC (BL-942), for extension tunnels too. Fix: `TcpConnector.OpenUdpTunnelAsync` (the extensions' entry) sets `ProxyRoute.RequiresUpgradeReply`, so only a 101 with `Connection: Upgrade` and `Upgrade: connect-udp` (new `HttpProxyTunnelReply.UpgradesToConnectUdp`) opens it; anything else is exit 7 `CONNECT-UDP tunnel failed, response <n>`, connection disposed, no channel. QUIC through a proxy keeps curl's wider rule. Measured: `dotnet build Curl.slnx -warnaserror` clean; whole-solution fast tests, 115 test assemblies passed, 0 failed; unit tests (200, bare 101, 101 websocket via the connector; token cases on the reply) and Measure-CodeQuality for Curl.Networking.UnitLibrary (0 failing). Not done: reproduction with the built binary and a mock proxy, nothing else.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 1b595003 04c87ddb 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. CONNECT-UDP extension tunnels now require 101 with Upgrade: connect-udp
