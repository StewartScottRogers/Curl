# ADR-1686: An HTTP/2 proxy that ends a CONNECT stream fails the transfer as curl does, and one that breaks HTTP/2 fails it at once

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6979 (STD-523). It adds to ADR-0408, which
decided how `--proxy-http2` tunnels.

## Context

The tunnel read frames through `Http2Connection`, whose reset, GOAWAY and protocol failures are not `IOException`s. Nothing between
the tunnel and the console caught them, so one refused CONNECT ended the whole run with exit 2: no `-w` line, no further URL, no
`--retry`. Failed reads while the CONNECT waited for its answer escaped the same way.

Measured with curl 8.24.0 (LibreSSL on Windows, OpenSSL 3.5.10 on Linux, nghttp2 1.71.0) against a mock h2 proxy:

| The proxy | Before the CONNECT's answer | In an open tunnel |
| --- | --- | --- |
| RST_STREAM with an error | 56 `Failure when receiving data from the peer` | 56 `HTTP/2 stream 1 reset by server (error 0x8 CANCEL)` |
| RST_STREAM with NO_ERROR | the same 56 | the end of the data (exit 52, 18 or 0 as the response stood) |
| GOAWAY, last stream 0 | the same 56 | 56, as a reset with `0x7 REFUSED_STREAM` |
| GOAWAY covering the stream, any error | goes on waiting | goes on |
| closes with `close_notify` | 7 `proxy closed connection` | 56 `Failure when receiving data from the peer` |
| closes without `close_notify`, or resets TCP | 56 with the TLS or socket text | the same |
| answers with a field before `:status` | 56 `process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed` | |
| answers with no field, or a `:status` that is no number | 56 `Failure when receiving data from the peer` | |
| is gone when the CONNECT is sent | 56 `Send failure: ...`, or the TLS alert that was waiting | |

A TLS handshake to the target that meets the end of the tunnel is exit 35 with the reset's text.

## Decision

- **Curl gives the exit codes and messages of the table**, `-v` lines included. An open tunnel throws
  `HttpProxyTunnelEndedException`, an `IOException`, so every protocol handler reports it as a failed receive;
  `CurlSocketErrorText.ReceiveFailure` gives its message. HTTP reports it as exit 56 when a send met it too.
- **A proxy that breaks HTTP/2 (a header block that cannot be decoded, a frame RFC 9113 forbids) fails the transfer at once**, exit 56
  with `Failure when receiving data from the peer`. curl sends GOAWAY and then waits for the proxy, until `-m` or for ever. The
  connection is dead, so waiting gains nothing.
- **END_STREAM from the proxy still ends the data.** RFC 9113 section 8.5 makes it the target's FIN; curl 8.24.0 misses it and waits.
  This was Curl's behaviour before, and it is recorded in `Documentation/Known-Upstream-Curl-Defects.md`.
- **The Schannel build prints the reset's text for exit 35 as well.** No Windows curl with both Schannel and HTTP/2 was at hand to
  measure; curl keeps the first message of a transfer, and its Schannel build does so for a socket reset in the handshake.

## Consequences

- A refused CONNECT is one failed transfer: `-w` is written, the next URL runs, `-Z` and `--retry --retry-all-errors` work.
- Left as it was: `--proxy-http2` still words its `-v` lines as curl 8.18.0 did (`Establish HTTP/2 proxy tunnel to`).
