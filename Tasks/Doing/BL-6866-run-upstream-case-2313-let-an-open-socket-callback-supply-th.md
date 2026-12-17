---
id: BL-6866
title: Run upstream case 2313: let an open-socket callback supply the connection and port lib2313
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2313.cs]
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

- [ ] An open-socket callback returning a connected socket supplies the connection of an easy handle, as curl 8.24.0, with a focused unit test.
- [ ] Case 2313 passes in the ratchet and is listed in PassingUpstreamCases.txt.
- [ ] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: e50cf82c 291b37ce 2ea827c4.
