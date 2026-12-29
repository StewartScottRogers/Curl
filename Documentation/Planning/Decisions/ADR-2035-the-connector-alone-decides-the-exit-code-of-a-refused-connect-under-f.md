# ADR-2035: The connector alone decides the exit code of a refused CONNECT under -f

- Status: Accepted
- Date: 2026-12-29
- Decided by Claude under Stewart's delegation (BL-7588)
- Supersedes in part: ADR-1465 (the result's authentication problem mark), ADR-1467 (the handler decides the exit code)

## Context

With `-f`, curl ends a transfer whose proxy refuses the CONNECT with 400 or above with exit 22. Each of the thirteen
protocol handlers that tunnel made that decision itself, from the status the failed connect carried. The status is
also there when the reply was broken or cut short, so all of them turned those failures into exit 22 too.

curl 8.24.0 does not (measured on Windows and Linux with a loopback proxy, over `http`, `https`, `ftp`, `ws` and
`imap`, BL-7588 Notes): it applies `-f` only once it has read a whole CONNECT reply.

| The proxy's reply, with `-f` | curl 8.24.0 |
| --- | --- |
| a whole `403` | 22 `The requested URL returned error: 403` |
| a whole `407` that draws curl's authentication problem | 22 `HTTP response code said error`, or on Windows the SSPI failure that came first |
| a `403` cut short, or a `407` whose answer is cut short | 56 `Proxy CONNECT aborted` |
| a NUL byte or a stray carriage return in a header | 8, with the reason |
| a header line without a colon | 43 `Invalid response header`; `ftp` and `imap` skip the line, so 22 |
| a `407` whose answer never comes before `-m` | 28 `Connection timed out after N milliseconds` |

## Decision

- `TcpConnector`'s tunnel failure is the one place that decides it. With `ConnectTarget.FailsOnHttpErrorStatus` a
  CONNECT reply read whole with 400 or above fails with exit 22 and curl's text; a reply with a failure of its own
  keeps that failure's exit code and text, whatever its status.
- A protocol handler sets `FailsOnHttpErrorStatus` for `-f` and passes the failed connect's exit code and message on.
- `ConnectResult.IsProxyAuthenticationProblem` is removed: only the handlers' own decision read it.

## Why

The connector is the only part that knows whether the reply was read whole, and it already had the flag, to write the
matching `-v` line. Handing "read whole" to thirteen handlers instead would have kept thirteen copies of one rule.

## Consequences

- A new protocol handler that tunnels has only to set `FailsOnHttpErrorStatus`.
- Another `IConnector` that opens tunnels must follow the flag itself, since no handler does it afterwards.
- A CONNECT through an HTTP/2 proxy and a CONNECT-UDP carry no status in the failed result and stay as they were.
