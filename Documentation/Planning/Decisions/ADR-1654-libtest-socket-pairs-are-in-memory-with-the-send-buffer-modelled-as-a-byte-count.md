# ADR-1654: Libtest socket pairs are in memory, with the send buffer modelled as a byte count

- Status: Accepted
- Date: 2026-12-17
- Task: BL-6866 (upstream test2313, lib2313.c)
- Decided by Claude under Stewart's delegation.

## Context

Upstream lib2313.c makes a `socketpair`, hands one end to libcurl through `CURLOPT_OPENSOCKETFUNCTION` (ADR-1652)
and plays the WebSocket server on the other. It shrinks the kernel buffers with `SO_SNDBUF`/`SO_RCVBUF` (4096
bytes, or 1 MiB) so `curl_ws_send` stops with `CURLE_AGAIN` or a partial count (ADR-1653), and on Linux shuts the
server end's reading down so the automatic PONG fails with `CURLE_SEND_ERROR`. Upstream's Windows build has no
`socketpair` and compiles the body out; kernels round and charge socket buffers differently, which upstream
allows for with a 1 MiB buffer.

## Decision

- A ported program makes pairs in `LibTestContext.SocketPairs` (`LibTestSocketPairs`, an
  `ISuppliedSocketConnections`). The harness gives each libtest invocation one table
  (`UpstreamCurlInvocation.SocketPairs`), puts it on the program's context and passes it to the program's engine as
  `EngineDialing.SuppliedSockets`. Pair numbers start at 23130.
- A pair (`LibTestSocketPair`) is two in-memory byte queues, never operating system sockets, so the test is a unit
  test (ADR-0421) and behaves the same on every platform.
- `SO_SNDBUF`/`SO_RCVBUF` are one number, `BufferSize`: how many bytes libcurl may have written that the server has
  not read. `IConnection.WriteWithoutBlockingAsync` takes only what that leaves; `WriteAsync`, which waits, takes
  everything, since nothing could drain the pair while it waited. The server's own writes are always taken whole.
- `shutdown(SHUT_RD)` is `ShutDownServerReading`: every later write on libcurl's end throws `IOException`, which
  the WebSocket sender answers with `CURLE_SEND_ERROR`.
- The port runs every step on every platform, the Linux-only shut-down step included. It leaves out the debug
  build's `CURL_WS_CHUNK_EAGAIN` idle ping, as curl's release build does.
- `SocketCallbackConnection`, the wrapper a close-socket callback puts around the connection, forwards
  `WriteWithoutBlockingAsync`, so the pair's limit reaches the sender rather than the default whole write. The
  other wrappers stay BL-6872's.

## Consequences

Case 2313 runs and passes in the ratchet on Windows, Linux and macOS with deterministic byte counts. A later port
that needs `socketpair()` uses the same table. Byte-exact kernel effects (per-write charging, rounding) are not
modelled; no ported case depends on them.
