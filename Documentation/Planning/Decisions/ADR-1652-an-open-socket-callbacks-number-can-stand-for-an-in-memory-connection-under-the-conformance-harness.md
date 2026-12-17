# ADR-1652: An open-socket callback's number can stand for an in-memory connection under the conformance harness

- Status: Accepted
- Date: 2026-12-17
- Task: BL-6866 (upstream test2313, lib2313.c)
- Decided by Claude under Stewart's delegation.

## Context

libcurl connects over the socket `CURLOPT_OPENSOCKETFUNCTION` returns; with `CURLOPT_SOCKOPTFUNCTION`
answering `CURL_SOCKOPT_ALREADY_CONNECTED` it uses that socket as it is, and `CURL_SOCKET_BAD` fails the
connect with `CURLE_COULDNT_CONNECT` (`lib/cf-socket.c`, `socket_open`, curl 8.24.0). Upstream lib2313.c
relies on that: it makes a `socketpair`, returns one end from the callback and plays the server on the
other end, with no server of the harness behind the URL (`ws://127.0.0.1:1/`).

Curl's production engine already does this (ADR-0903, CGR-036): `SocketCallbackConnector`'s
`AttemptSocketOpener` hands the returned operating system handle to the dialer, which adopts it
(`TcpDialer.DialSuppliedSocketAsync`). Under an `EngineDialing` - the conformance harness, whose servers are
in memory - the dialer is never handed the socket, because libtests such as lib1960 return numbers no
operating system made; the engine dials the harness's server instead. So a libtest had no way to make the
socket it returns be the transfer's connection, and lib2313 could not run.

## Decision

`EngineDialing` takes an optional `ISuppliedSocketConnections` (`SuppliedSockets`, in
`Curl.Protocol.Abstractions`): the in-memory connections socket numbers stand for. Under an
`EngineDialing`, when the open-socket callback returns a number that table names, the attempt's decision is
`TcpSocketOpenDecision.SuppliedAs(connection)` and `SocketOpenerTcpDialer` returns that connection as the
attempt's, with no dial (local end point `0.0.0.0:0`). Every other number dials as before, so lib1960's
stand-in number still reaches the harness's server. Each connection is taken once. The socket-option and
close-socket callbacks run as for any other socket, and `CURL_SOCKET_BAD` still fails with exit 7 without
asking the table. Production engines have no `EngineDialing` and are unchanged.

This is the smallest change: no new public API in `Curl.Api` or `Libcurl` (a managed application already
returns an operating system socket handle, which production adopts), and the harness alone decides what a
number stands for.

## Consequences

The harness can give a libtest an in-memory socket pair whose one end becomes the transfer's connection.
lib2313 itself also needs `curl_ws_send` to stop on a full send buffer with `CURLE_AGAIN` and a partial count,
and an auto-PONG queued behind a partly sent frame, as `lib/ws.c`'s `ws_enc_send` and `ws_enc_add_pending`
do; Curl's WebSocket send writes each frame whole. That is a task of its own, which BL-6866 waits on.
