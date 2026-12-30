# ADR-2037: A CONNECT reply's header lines count until the transfer's own server is heard

- Status: Accepted
- Date: 2026-12-29
- Decided by Claude under Stewart's delegation (BL-7587)
- Supersedes in part: ADR-1434 (which replies' lines `%{num_headers}` counts)

## Context

ADR-1434 put a proxy's CONNECT reply on every transfer's report. BL-7510 then found that curl 8.24.0 gives 0 for
`%{num_headers}` once an `ftp`, `imap`, `pop3`, `smtp` or `gopher` transfer has run through its tunnel, and left the
lines out for those schemes always. Curl was then wrong when the proxy refused, or the server said nothing.

curl 8.24.0, measured on Windows and Linux with a loopback proxy over 15 schemes and 15 replies (BL-7587 Notes):

| What happened | `%{num_headers}` |
| --- | --- |
| the reply refused the tunnel, was broken, or was cut short by a close or a time limit | its header lines, for every scheme |
| the tunnel opened and the server has sent nothing | the reply's lines; 0 for `gopher` |
| the tunnel opened and the server has sent a line | 0 for `ftp`, `imap`, `pop3` and `smtp`, the reply's lines for `telnet` and `dict` |
| the server has sent a whole status line of its own (`http`, `ws`) | its own header lines |
| `--suppress-connect-headers` | the reply's lines never count; `%{size_header}` is unchanged |

A header line is any line with a colon, the first one included; a folded line belongs to the one before it.

## Decision

- `ConnectReplyHeaderCountingRule` gives each scheme one of `UntilOwnHeaders`, `UntilTunnelOpens` and
  `UntilServerReplies`; `--suppress-connect-headers` makes it `Never`. `ConnectionEndPointRecorder` applies it.
- `ConnectReplyCountingTransferEvents` goes around the events of a transfer that sends CONNECT to an HTTP proxy, when its
  scheme needs to know that the server has sent a line, or under `--suppress-connect-headers`, which it carries. The
  recorder forgets the lines at each new tunnel.
- `HttpProxyTunnelReply.HeaderCount` counts lines with a colon. A reply with a `Content-Length` that is no number keeps
  its status and lines.
- The lines of a CONNECT reply that had ended when a time limit cut it short are written, shown and counted.
- `MultiplexedConnectResult` carries the proxy's reply to CONNECT-UDP, as `ConnectResult` does for CONNECT, so QUIC
  through a proxy reports the same three values. A reply line without a colon ends it with exit 43.

## Why

Whether the server spoke is known only while the transfer runs. Its events already pass every line the server sends, so
no protocol handler had to change. Telling the recorder from each of the four handlers would have been four copies.

## Consequences

An FTP data connection's own CONNECT is counted with the control connection's rule, so its refused reply can differ
from curl by the control connection's own lines (BL-7587 Notes).

**Amended 2026-12-29 (BL-7599):** as curl 8.24.0 was measured to do, a data tunnel that does not open leaves `%{http_code}`
000, a CONNECT reply that ended drops the control connection's lines from `%{num_headers}`, and replies that broke off add
their lines together.

**Amended 2026-12-29 (BL-7634):** the 000 holds from the moment the data CONNECT is asked, so it is also the report of one
that `-m` ends while its reply stalls (curl 8.24.0 measured on Windows, a stalled 200 and a stalled 403).

**Amended 2026-12-29 (BL-7606):** of a reply a time limit cut short, only the lines curl 8.24.0 has taken are written, shown
and counted: an ended line, once a byte of the next line has arrived that does not fold onto it (measured on Windows and
Linux).
