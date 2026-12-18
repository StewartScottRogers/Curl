# ADR-1656: The TCP connection and its plaintext wrappers write without waiting; TLS keeps the waiting write

- Status: Accepted
- Date: 2026-12-17
- Task: BL-6872 (follows ADR-1653)
- Decided by Claude under Stewart's delegation.

## Context

ADR-1653 added `IConnection.WriteWithoutBlockingAsync` (default: the whole write, waiting) so a connect-only
`curl_ws_send` answers `CURLE_AGAIN` or a partial count, as libcurl's `Curl_senddata` does on its non-blocking
sockets. Only the conformance harness's in-memory socket pair overrode it, so over a real socket whose peer had
stopped reading the send still waited.

## Decision

- `StreamConnection` sends through `NonBlockingSocketSend` when its stream is a `NetworkStream`: the socket is put
  in non-blocking mode for the one `Socket.Send` and put back, and the count taken is answered, 0 on
  `WouldBlock` or `NoBufferSpaceAvailable`; any other socket error is an `IOException` carrying the
  `SocketException`, as a `NetworkStream` write fails, which the WebSocket sender turns into a send error. A
  blocking-mode send was rejected: on Windows it waits for the peer when the buffer holds more than the send buffer.
  Non-blocking mode does not disturb a read the WebSocket keeps pending (a read waits on readiness whichever the
  mode; measured on Windows with a pending read). A stream with no socket under it takes the interface's default.
- Measured difference kept, not hidden: a non-blocking send on Windows loopback may take a whole 64 MiB buffer
  (the stack buffers past `SO_SNDBUF`), where Linux and macOS take only what the buffer holds. libcurl sees the same
  from the same calls, so the answer follows the platform, as curl's does.
- `PooledConnection`, `ReadAheadServedConnection` (the plaintext connection TLS clearing hands back) and
  `SocketActionGatedConnection` forward the call to the connection they wrap. The gated one does not wait for the
  application's writable signal: `Curl_senddata` asks the socket at once and the application polls on `CURLE_AGAIN`.
- `TcpIoTraceConnection` forwards it and writes the send line for the bytes actually taken,
  `[TCP] send(len=<n>) -> 0, <taken>`, or `[TCP] send(len=<n>) -> 81, 0` (`CURLE_AGAIN`, as its read's would-block line)
  when none were.
- The HTTP exchange wrappers (`HttpEarlyResponseConnection`, `HttpFirstByteTimingConnection`, `HttpContinueWaitConnection`,
  `HttpPrefixedConnection`) belong to one request's exchange, not to the upgraded connection a connect-only
  WebSocket keeps, and keep the default.
- TLS (`SslStreamConnection`, `HandBuiltTlsConnection`, `EarlyDataTlsConnection`) keeps the default, waiting write.
  `SslStream` encrypts a whole TLS record and writes it to the transport as one operation and cannot write a record
  partly or report that the transport would block, so a prefix of the bytes cannot be taken without waiting; OpenSSL
  can (`SSL_MODE_ENABLE_PARTIAL_WRITE`, `SSL_ERROR_WANT_WRITE`) and Schannel buffers, so a connect-only `wss://`
  send on a stalled peer waits where curl answers `CURLE_AGAIN`. Closing that needs a hand-built TLS record layer
  over the non-blocking socket, which is out of scope here and recorded as a known difference.
