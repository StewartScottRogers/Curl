# ADR-1493: The meter of a transfer that fails in a CONNECT tunnel gets no newline

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6131)
- Supersedes in part: [ADR-0990](ADR-0990-a-refused-connect-tunnel-is-past-connect-for-the-progress-meter.md)

## Context

Without `-s`, curl draws its progress meter for a transfer that fails in an HTTP proxy's CONNECT
tunnel. Curl drew it only for the HTTP schemes, and put a newline between the zero row and the
`curl: (N)` line.

Measured on Windows against the Schannel builds of curl 8.21.0, 8.22.0 and 8.23.0, with
`-m <s> -o NUL -p -x <proxy> <url>`, for `https://` and `imaps://`, with a refused CONNECT (407),
a TLS handshake answered with garbage and one that times out after the CONNECT (and, on 8.21.0,
a tunnel closed after the CONNECT, a proxy that never answers, and `-f` with a 407): each
writes the two header lines, `\r` and the zero row, then `curl: (N) ...` straight after the row.
ADR-0990 recorded a newline there for a refused CONNECT. A failure after the connection opened
(an IMAP login refused through the tunnel) still ends the meter with a newline.

## Decision

- `CurlCommandRunner` draws the meter of a failed transfer whose report carries a proxy CONNECT
  status and that no handler reported started, and writes no newline after its rows. The rule is
  in the runner, so it holds for every scheme.
- `HttpProtocolHandler` no longer reports a first request started when its CONNECT fails. A retry
  whose new CONNECT fails still reports its request; that case is unmeasured and left as it was.
- The same holds on every platform: the difference measured is between a transfer that opened
  its connection and one that did not, not between TLS libraries.

## Consequences

`CurlCommandRunnerTunnelHandshakeMeterTests` and both `Cgr242Tests` classes pin it. curl draws
the meter earlier still, as the CONNECT request is sent: under `-v` its lines sit between the
CONNECT request and the proxy's reply, it appears when the proxy never answers, and `-#` draws
its spinner. Curl does none of those three yet (BL-6134).
