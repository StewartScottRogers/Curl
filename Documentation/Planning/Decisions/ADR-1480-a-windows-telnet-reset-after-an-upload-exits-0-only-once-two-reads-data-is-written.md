# ADR-1480: A Windows TELNET reset after an upload exits 0 only once two reads' data is written (BL-6108)

Status: Accepted. Decided by Claude under Stewart's delegation. Amends ADR-1418.

## Context
Fitness finding STD-201 (review of 2026-11-28): the server sends its negotiation, then the
subnegotiation requests, then `login: `, reads until it sees `quit` in the upload, sends a last
line and closes with client data unread, so the close is a reset. Under ADR-1418 writing
`login: ` after the last send made a later reset exit 0, so Curl wrote `login: ` only and
reported success.

Measured on 2026-11-28 on Windows against a loopback server with that script
(`-t TTYPE=vt100 -t XDISPLOC=host:0 -t NEW_ENV=USER,bob -T file`, 60 runs each):

| Server's pause between the requests and `login: ` | curl 8.21.0 (Schannel) | Curl before | Curl after |
|---|---|---|---|
| 20 ms | `0/22` x16, `56/7` x44 | `0/22` x2, `0/7` x55, `56/0` x3 | `0/22` x2, `56/7` x58 |
| two sends back to back | `0/22` x14, `55/0` x13, `56/0` x1, `56/7` x32 | `0/22` x6, `56/0` x54 | `0/22` x1, `56/0` x58, `56/7` x1 |

## Decision
On Windows, once upload bytes have been sent, a failed read is exit 0 only when data from at
least two reads has been written to the output and nothing has been sent since the last of it.
Otherwise it is exit 56. One piece of data may be only the server's prompt, so it does not
show that the upload was answered. ADR-1352's cases and ADR-1418's other case stand. The rule
is `TelnetOutbox.FailedReadIsReceiveError`.

## Consequences
- The finding's loop never reports exit 0 with only the prompt written.
- A server that answers an upload with its only data, in one read, and then resets now ends in
  exit 56 with all the data written, where curl may exit 0. Nothing a .NET read reports
  separates this from a lost answer, and success for truncated output is the worse error.
- A server that has sent data in two or more reads before the lost one, the last of them after
  the client's last send, still ends in exit 0.
- A session with no upload bytes sent keeps ADR-1352's rule. Linux and macOS keep ADR-1382.
