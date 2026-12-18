---
id: BL-6866
title: Run upstream case 2313: let an open-socket callback supply the connection and port lib2313
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6867]
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2313.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/LibTestContext.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-17
completed:
---
# BL-6866 — Run upstream case 2313: let an open-socket callback supply the connection and port lib2313

## Goal

Upstream case 2313 (lib2313.c, a websocket PONG queued while the send buffer is blocked) runs in the conformance harness and passes.

## Context

Found by BL-6864. lib2313.c opens a `socketpair`, returns one end from `CURLOPT_OPENSOCKETFUNCTION` with `CURLSOCKOPT_ALREADY_CONNECTED` so libcurl talks to the test over it, sets `CURLOPT_CONNECT_ONLY` 2, and drives `curl_ws_send`/`curl_ws_recv` against a send buffer shrunk with `SO_SNDBUF`, expecting `CURLE_AGAIN`, a PONG queued behind a partly sent frame, and a refused oversized `CURLWS_OFFSET` frame (`CURLE_BAD_FUNCTION_ARGUMENT`). Curl's open-socket callback only observes the socket the engine opened (`SocketCallbackConnector`, an opaque `CurlSocket`), so the engine cannot take a socket from the callback; the harness cannot run the program until it can. The program has also to be ported with a native socketpair seam and the websocket send path's partial-send and PONG-queue behaviour checked against 8.24.0.

## Acceptance criteria

- [x] An open-socket callback returning a connected socket supplies the connection of an easy handle, as curl 8.24.0, with a focused unit test.
- [ ] Case 2313 passes in the ratchet and is listed in PassingUpstreamCases.txt.
- [ ] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

- 2026-12-17 (lane 2, first run): criterion 1 done. Production already connects over the operating system socket the open-socket callback returns (ADR-0903, CGR-036, `Cgr036Tests.ConnectAsync_OpenSocketSuppliesAConnectedSocket_UsesItAndNotTheTargetsAddress`); the gap was the conformance harness, whose `EngineDialing` never hands the dialer the socket. ADR-1652 adds `ISuppliedSocketConnections` (`Curl.Protocol.Abstractions`), `EngineDialing.SuppliedSockets` and `TcpSocketOpenDecision.SuppliedAs`: a number the table names is the transfer's in-memory connection with no dial; any other number dials as before; `CURL_SOCKET_BAD` still exits 7 (`SuppliedSocketConnectionTests`, `SocketOpenerTcpDialerTests.DialAsync_WithASuppliedConnection_GivesThatConnectionWithoutDialing`).
- Case 2313 is not ported yet: it needs `curl_ws_send` to stop on a full send buffer with `CURLE_AGAIN`/partial counts and the auto-PONG queued behind a partly sent frame (`lib/ws.c` `ws_enc_send`, `ws_enc_add_pending`), which Curl's WebSocket send does not do - it writes each frame whole, so the program would hang on its first 4096-byte send buffer. That is BL-6867, which this task now depends on.
- Remaining here once BL-6867 is done: an in-memory socket pair for libtests (a `LibTestContext` member whose table the harness passes as `EngineDialing.SuppliedSockets` in `UpstreamConformanceTests`), with `SO_SNDBUF`/`SO_RCVBUF` modelled as a capacity so the scenarios are deterministic on every platform (no real kernel buffers, which would also make it an Integration test); the port of lib2313 over it (curl's Windows build compiles the body out - no `HAVE_SOCKETPAIR` - so upstream passes trivially there, but the port runs it everywhere; the `__linux__` `SHUT_RD` step needs a pair end whose write fails with `CURLE_SEND_ERROR`); and the ratchet line.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: e50cf82c 291b37ce 2ea827c4.
- 2026-12-17: Doing -> Backlog. Criterion 1 done (ADR-1652, harness open-socket seam); lib2313 needs non-blocking curl_ws_send with a queued auto-PONG first, filed as BL-6867, which this now depends on.
- 2026-12-17: Backlog -> Doing. Criteria at claim: e50cf82c 291b37ce 2ea827c4.
