---
id: BL-6531
title: Fix fitness finding EXT-174: `--proxy-digest` and `--proxy-anyauth` are ignored for CONNECT-UDP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt174Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6531 — Fix fitness finding EXT-174: `--proxy-digest` and `--proxy-anyauth` are ignored for CONNECT-UDP

## Goal

EXT-174 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--proxy-digest` and `--proxy-anyauth` are ignored for CONNECT-UDP. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-174`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Probable (behaviour confirmed; not compared with the TCP CONNECT path in the same run) · **Area:** coap and dns through an HTTP proxy
- **Setup:** a mock proxy that answers every CONNECT-UDP request without valid credentials with `407` and `Proxy-Authenticate: Digest realm="r", nonce="n", qop="auth"`.
- **Repro:** `curl-port -sS -m 15 --proxy-anyauth -U u:p -x http://127.0.0.1:28080 coap://127.0.0.1:28053/ -w "[%{exitcode}]\n"` (and with `--proxy-digest`).
- **Expected:** authentication negotiation as for TCP CONNECT through the same proxy: a second request with `Proxy-Authorization: Digest …`. If only pre-emptive Basic is supported, ADR-1546 should say so and the port should refuse or warn when another scheme is asked for.
- **Actual:** one request, then exit 7 on the 407.
- **Likely location:** `TcpConnector.UdpTunnel.cs`, `HttpProxyTunnel.BuildConnectUdpRequest`.
- **Acceptance check:** against a Digest proxy the second request carries `Proxy-Authorization: Digest` and the transfer exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] against a Digest proxy the second request carries `Proxy-Authorization: Digest` and the transfer exits 0.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt174Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: f4fc370d 45729038 06ae493a efc6e1b7.
