# ADR-1653: curl_ws_send writes what the connection takes without waiting and queues the auto-PONG

- Status: Accepted
- Date: 2026-12-17
- Task: BL-6867 (for upstream test2313, lib2313.c, BL-6866)
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0's connect-only `curl_ws_send` (`lib/ws.c`: `ws_enc_send`, `ws_enc_write_payload`, `ws_flush`,
`ws_enc_add_pending`, `ws_payload_unsent`) encodes a frame into `ws->sendbuf`, a buffer of two 65535-byte chunks
with a soft limit, and writes it with `Curl_senddata`, which never waits. It answers `CURLE_OK` with the payload bytes
the socket took, or `CURLE_AGAIN` when not even the head and one payload byte went out; the caller then calls again
with the rest of the same frame (fewer bytes than are already buffered, or more than the frame has left, is
`CURLE_BAD_FUNCTION_ARGUMENT`), and a new frame starts only once the buffer is written. A received PING's PONG is kept
as `ws->pending` (one, a newer PING's replacing it) and goes into the buffer only once no frame has payload left to
encode, so it never lands inside a data frame; `curl_ws_recv` writes it before it answers, and a failed write turns
its `CURLE_AGAIN` into the write's error. Inside a callback libcurl writes and waits instead.

Curl's `ManagedEasyWebSocket` wrote each frame whole and each PONG at once with `IConnection.WriteAsync`, so on a
connection whose peer is not reading a send waited, and a PONG could land inside a frame sent in parts. `IConnection`
had no way to write without waiting.

## Decision

- `IConnection` gains `WriteWithoutBlockingAsync`, answering how many bytes from the front of the buffer the transport
  took now. Its default writes and flushes the whole buffer and answers its length, so every existing connection keeps
  behaving as before; a connection that knows how much fits without waiting overrides it (the conformance harness's
  in-memory socket pair, BL-6866).
- `ManagedEasyWebSocketSender` ports the encoder above into a `WebSocketSendBuffer`: the same counters (`sendbuf_payload`,
  `sendbuf_out`, `data_end`, `control_end`, `send_unreported`), the same answers, and one owed PONG. The buffer counts as
  full at 131070 bytes (two chunks) rather than modelling the bufq's chunk and spare-chunk bookkeeping: the two agree
  whenever the buffer is written from empty, as every frame start does, and the chunk layout is not observable through
  the API. Because the buffer can only be full while it holds payload of the current call, `ws_enc_send`'s
  "nothing buffered, `CURLE_AGAIN`" branch cannot be reached and is left out.
- Sends from a perform's write callback (not connect-only) write and wait, as libcurl does inside a callback.
- A pong that cannot be written when the upgrade's own bytes carried the ping still fails the stream with
  `CURLE_SEND_ERROR` (unchanged).

`Curl.Api`'s `CurlWebSocket` already retries `CURLE_AGAIN` and sends the rest after a partial count, and the console's
`--ws` does not use this path, so neither changes.

## Consequences

On the default (whole-write) connections nothing a caller sees changes. Over the harness's in-memory socket pair the
send, receive and PONG order match curl 8.24.0 byte for byte, which lib2313 checks. The TCP connection and the
connections that wrap it (TLS, pool, trace) keep the default, so a connect-only send over a real socket whose peer stops
reading still waits rather than answering `CURLE_AGAIN`; making them write without waiting is follow-up work of its own.
