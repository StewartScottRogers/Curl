# ADR-2049: The [TCP] trace holds its lines until the dial tells its local end

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation

## Context

Under `--trace-config tcp`, curl 8.24.0 writes `[TCP] local address <address> port <port>` right
after `cf_socket_open()`: `127.0.0.1 port 62773` for a loopback connect that succeeds, and
`0.0.0.0 port 62774` for one its Windows build sees refused. Curl wrote `0.0.0.0 port 0...` (ADR-0357,
ADR-0100), which Surly's fitness review reported again (STD-564, BL-7707). .NET tells a socket's local
end once the connect ends, and `ITcpDialer` gives it with the connection.

## Decision

`ConnectAttemptTraceEvents` holds every line after `cf_socket_open()`, while `tcp` is traced, until
the dial ends, then writes the `local address` line in curl's place, followed by the held lines. The
line's trailing `...` is dropped, as curl writes none.

An attempt with no local end to tell (refused on an unbound socket, cancelled, or still dialling when
the next attempt opens) is written `<unspecified> port 0`, as its `connect to ... failed` line is
(ADR-0100).

## Consequences

The order of the lines is curl's; under `tcp` tracing they appear when the dial ends rather than as the
socket opens, so `--trace-time` stamps them then. Without `tcp` tracing nothing is held. The dialer
interface and its wrappers are unchanged.
