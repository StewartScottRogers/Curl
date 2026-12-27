# ADR-1977: A proxy that closes inside a 407 refuses, when the CONNECT carried credentials

- Status: Accepted
- Date: 2026-12-27
- Decided by Claude under Stewart's delegation (BL-7096, BL-7047, STD-564)

## Context

Curl exited 56, `Proxy CONNECT aborted`, whenever a proxy closed the connection inside its reply to a CONNECT.
curl 8.24.0 exits 7 for some of those replies. Measured on loopback, on Windows and on Linux, with raw replies cut
in the head, in a `Content-Length` body and in a chunked body, for each scheme sent and each scheme offered.

| The CONNECT | The cut reply | curl 8.24.0 |
| --- | --- | --- |
| carried a `Proxy-Authorization` line: its own, or one of `--proxy-header`, even empty | `407` that leaves a scheme curl knows | `Proxy CONNECT connection closed`, then as for a whole `407`: a new connection when there is an answer, else exit 7 |
| the same | `407` that leaves none, or another status | `Proxy CONNECT aborted`, exit 56 |
| carried none | any | `Proxy CONNECT aborted`, exit 56 |

- A scheme is left when the last known challenge drew no `authentication problem` line. Basic, Digest, Negotiate and
  Bearer count as known. NTLM and `Foo` do not (neither reference build has NTLM).
- A read that fails, a reset for instance, is always exit 56.
- A cut head keeps its status and the lines that had ended, in `%{http_connect}`, `%{num_headers}`, `%{size_header}`,
  `-v` and `-i`. A line that had not ended is not shown.

## Decision

- `ProxyConnectClosure.Judge` applies the table to each CONNECT's reply, before its `-v` lines are written.
- `HttpProxyTunnelReply.MessageWhenClosed` carries the message to the code that discards the body.
- A CONNECT-UDP reply is not judged and stays exit 56: curl's rule for it was not measured.

## Consequences

- `--proxy-anyauth` and a stale Digest go on after such a close, on a new connection, as in curl.
- The early end of a `Content-Length` body is now written as a `-v` line too.
