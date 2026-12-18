---
id: BL-6867
title: curl_ws_send stops on a full send buffer with CURLE_AGAIN and queues the auto-PONG behind a partly sent frame, as curl 8.24.0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyWebSocket.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyWebSocketSender.cs, Transfer/Engine/Curl.Engine.UnitLibrary/WebSocketSendBuffer.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedEasyWebSocketSendBufferTests.cs, Transfer/Engine/Curl.Engine.UnitTests/LimitedWriteConnection.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnection.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/IConnectionTests.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6867 — curl_ws_send stops on a full send buffer with CURLE_AGAIN and queues the auto-PONG behind a partly sent frame, as curl 8.24.0

## Goal

A connect-only `curl_ws_send` on a connection that cannot take more bytes returns at once - `CURLE_AGAIN` with nothing sent, or `CURLE_OK` with the payload bytes actually flushed - instead of waiting for the whole frame to be written, and an auto-PONG received meanwhile goes out after the partly sent frame, as curl 8.24.0's `lib/ws.c` does.

## Context

Found by BL-6866, which waits on it to run upstream case 2313 (lib2313.c). `ManagedEasyWebSocket.SendAsync` writes each frame whole (`TryWriteAsync` awaits `WriteAsync` and `FlushAsync`), and `DecodeAsync` writes an auto-PONG at once, so on a connection whose peer is not reading the send blocks and a PONG could land inside a partly sent frame. curl 8.24.0 (`lib/ws.c`: `ws_enc_send`, `ws_enc_write_payload`, `ws_enc_add_pending`, `ws_payload_unsent`, `ws_flush`) encodes into `ws->sendbuf`, a bufq of two `WS_CHUNK_SIZE` (65535) chunks with a soft limit, flushes without blocking outside a callback, reports only flushed payload bytes (`CURLE_AGAIN` when not even the head and one payload byte went out), refuses a smaller `buflen` than already buffered and a larger one than the frame has left with `CURLE_BAD_FUNCTION_ARGUMENT`, keeps one pending control frame (`ws->pending`, overwritten by a newer PING's PONG) and adds it only once the data frame has no payload left, and `curl_ws_recv` flushes it. Read `lib/ws.c` at `curl-8_24_0` and `tests/libtest/lib2313.c` for the scenarios. A non-blocking partial write needs a seam on `IConnection` (default: the whole write, as now) that the conformance harness's in-memory socket pair (BL-6866) and the TCP connection implement; describe the decision in an ADR. ADR-1652 made the socket an open-socket callback returns usable under the harness.

## Acceptance criteria

- [x] A connect-only `curl_ws_send` on a connection that takes only part of a frame answers `CURLE_OK` with the payload bytes flushed, or `CURLE_AGAIN` with 0 when no payload byte went out, and a later call with the rest finishes the frame, with focused unit tests.
- [x] An auto-PONG for a PING received while a data frame is partly sent goes out after that frame's last byte and before the next frame, and a standalone PING's PONG is sent before `curl_ws_recv` answers `CURLE_AGAIN`, with focused unit tests.
- [x] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

- 2026-12-17 (lane 2): ADR-1653. `IConnection.WriteWithoutBlockingAsync` (default: whole, waiting write) is the seam; `ManagedEasyWebSocketSender` ports `ws_enc_send`/`ws_flush`/`ws_enc_add_pending` over a `WebSocketSendBuffer` (full at 2 x 65535); sends from a perform's write callback still wait. `ManagedEasyWebSocketSendBufferTests` over `LimitedWriteConnection` (20 cases). Measure-CodeQuality: Curl.Engine.UnitLibrary 100/100, 0 failing; Curl.Protocol.Abstractions.UnitLibrary 0 failing (its run also ran every consumer's fast tests, Conformance included, all green). The TCP connection and its wrappers keep the default: filed as BL-6872.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 69e11c20 ae41b6d1 2ea827c4.
- 2026-12-17: Doing -> Done. connect-only curl_ws_send answers CURLE_AGAIN or a partial count on a full connection and queues the auto-PONG behind a partly sent frame, as curl 8.24.0 (ADR-1653)
