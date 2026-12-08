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
completed: 2026-12-07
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

- [x] against a Digest proxy the second request carries `Proxy-Authorization: Digest` and the transfer exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt174Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `TcpConnector.ExchangeUdpTunnelRequestAsync` built the CONNECT-UDP `Proxy-Authorization` once (pre-emptive, no challenges) and `RequestUdpTunnelAsync` turned any non-opening reply, a 407 included, into exit 7. Nothing answered the proxy's challenge, so `--proxy-digest`/`--proxy-anyauth` never produced a second request.

Fix: `TcpConnector.UdpTunnel.cs` now runs the same 407 handling a CONNECT does (`AnswerProxyChallengeAsync`): the answer goes on the same connection when the 407 leaves it reusable, else on a new one (up to `MaxProxyReconnects`, then exit 7 'Could not connect to server'); a refused second answer, an unanswerable scheme and an authenticator failure end in exit 7 / the authenticator's exit code. The Digest stale-nonce flag now reaches the -v reply lines. Applies to the extension tunnel and to QUIC through a proxy, which share the code.

Verified: new `FitnessExt174Tests.cs` (7 tests, mock proxy via ScriptedConnection: Digest and Any on a closed connection, Digest on a kept connection, refused answer, Basic-only vs Digest challenge, reconnect limit, authenticator failure). Build -warnaserror clean; Curl.Networking.UnitTests 5597 passed; whole solution fast tests green; Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing (100/100).

Not verified: no real curl measurement (the finding is Part B, judged against spec; behaviour mirrors curl's CONNECT path in this repo). No TLS (HTTPS proxy) 407 test for UDP. ADR-1546 not edited.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: f4fc370d 45729038 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Fixed: CONNECT-UDP answers 407 Digest/anyauth like CONNECT
