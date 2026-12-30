# ADR-2039: A broken CONNECT-UDP tunnel ends as the connect it is part of

Decided by Claude under Stewart's delegation, 2026-12-29 (BL-7598, BL-7603, BL-7627). Supersedes ADR-1987, and in part ADR-1986 (its
`--connect-timeout` row).

## Context

curl 8.24.0 was measured on Windows and Linux with `--http3-only -p -x` through loopback proxies that speak HTTP/1.1 and,
with `--proxy-http2`, HTTP/2. On Linux the proxy ran beside curl: Docker's relay turns a reset into a clean close.

| The tunnel | curl 8.24.0 |
| --- | --- |
| any failure once the TCP connection to the proxy is open, with or without a reply, over both versions | `%{num_connects}` 1; 0 when the proxy refused the connection |
| no complete reply before `--connect-timeout` | 28 `Proxy CONNECT aborted due to timeout` |
| open and silent, `--connect-timeout 3` | 28 `Connection timed out after N milliseconds` in every run on Linux, and on Windows whenever the reply took 700 ms; 55, ngtcp2's handshake expiry, in some Windows runs with an immediate reply |
| a read of the proxy's connection fails | 56 with the socket error's, the TLS library's or the HTTP/2 stream's own words |
| a write fails, HTTP/1.1 proxy | 55 `Send failure: ...` |
| a write fails, HTTP/2 proxy | 56 |

ADR-1986 and ADR-1987 took exit 55 for `--connect-timeout`. Both timers run for the same length: curl's connect limit from
the connect's start, ngtcp2's from the handshake's. ngtcp2's can be seen first only when both end in the same millisecond.

## Decision

- `MultiplexedConnectResult.IsTcpConnectedBeforeFailure` says that the proxy was connected, and the engine counts it. A
  cancellation carries the same.
- `--connect-timeout` ends a silent handshake in a tunnel with exit 28 and `Connection timed out after N milliseconds`, and
  an awaited CONNECT-UDP reply with the words of a CONNECT's.
- `HttpTransferDeadline` no longer keeps exit 55: no connector gives it at the limit any more.
- `CapsuleDatagramChannel.Break` keeps the failed read, or the failed write of an HTTP/2 stream, so `QuicDialer` words it through
  `CurlSocketErrorText` as every protocol does. The channel throws exactly a `SocketException`: `coap` and `dns` take a subclass
  for a refused UDP port, so the subclass thrown at first ended them with exit 7, not 56 (BL-7612).
- A CONNECTION_CLOSE that cannot be sent is passed over by `QuicConnection`, for a socket error as for an `IOException`: the
  transfer keeps its result and the channel is disposed (BL-7612).
- A read of the tunnel that the QUIC loop's own cancel aborts keeps `SocketError.OperationAborted`, which the loop takes for
  its cancel (BL-5565). As a broken tunnel it failed 1 of 72 working transfers on Windows with exit 56; with the fix, 0 of 360.
- `--http3` whose proxy breaks both tunnels ends with the QUIC attempt's exit code and the TCP attempt's message, and
  `%{num_connects}` and `%{size_header}` count both attempts. curl 8.24.0 did so in 20 runs of each of 24 ways to break
  them, over HTTP/1.1 and HTTP/2 proxies, on Windows and Linux (BL-7603). An attempt that was refused before it opened anything,
  as `--ssh-jump` refuses QUIC, leaves the other's result as it is.
- A time limit is the exception to the QUIC code (BL-7627). `-m`, and `--connect-timeout` during the TLS handshake inside the
  tunnel, end the transfer with 28, curl's own `Connection timed out after N milliseconds`. `--connect-timeout` during the wait
  for the CONNECT reply ends only the TCP attempt (`Proxy CONNECT aborted due to timeout`), and the QUIC code stands: 7 after a
  refused CONNECT-UDP, 56 after a reset one (55 on Linux when the write met the reset). Measured with curl 8.24.0 over an HTTP/1.1 proxy, 8 runs each on Windows and 10 on Linux. The same
  clock keeps 28 without a proxy. `%{num_connects}` is each attempt's own count, taken before the code is picked: 2 when both
  reached the proxy, 1 when it refused the second.

## Consequences

A tunnel the proxy closes cleanly stays exit 56 at once, where curl waits for a time limit
(`Documentation/Known-Upstream-Curl-Defects.md`). Whether a reset is seen by the read (56) or by the write (55) of an HTTP/1.1
tunnel depends on which comes first, in curl as in Curl.

With `--http3` the QUIC attempt's code is the transfer's, so both differences reach it too: 56 at once for a tunnel closed cleanly,
where curl gives 28 at the time limit, and 56 where curl gives 55 on Linux for an HTTP/1.1 tunnel the proxy closed altogether.
Both have one cause. curl reads the tunnel's end, passes over it and goes on until something else ends the transfer: its next QUIC
probe, 1.5 s later in three traced runs, which Linux refuses with `Broken pipe` once the proxy's socket is gone, or the time limit when the
proxy closed only its sending side. When the end is read the two look alike; only the answer to a later write tells them
apart. Giving 55 every time would therefore take a wait of unknown length for every ended tunnel, so Curl ends at once with 56
for both (BL-7603).
