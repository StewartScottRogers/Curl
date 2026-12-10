# ADR-1575: The hand-built TLS read takes in a record the socket already holds, to report close_notify with the data

Status: Accepted. Decided by Claude under Stewart's delegation (STD-343, BL-6556).

## Context

On Windows, curl's Schannel build takes in everything the socket holds, so the server's `close_notify`, sent right
after the response, is written to `-v` before the headers (`* schannel: server close notification received (close_notify)`
sits between `Request completely sent off` and `< HTTP/1.0 200 ok`). The hand-built TLS client (the `--cacert`
revocation route) reads one record at a time and noted the alert only at the read that returned 0, after the body.

## Decision

After a read that returned data, `HandBuiltTlsConnection` asks whether the plain socket under it holds unread bytes
(`HasUnreadTransportBytes`; only a non-secure connection with a socket handle is asked). If it does, it calls the TLS
stream's new `ReadAheadAsync`, which takes in the next record when the last one's plaintext is all read and keeps it for
the next read; a failure it meets is left to the next read. A `close_notify` found that way is reported before the data
is returned. The 0 read then writes only the `prior call` and `{ [0 bytes data]` lines. A server whose alert has not yet
arrived is reported at the 0 read as before. The OpenSSL build reports none of it.

## Consequences

Nothing blocks: the read-ahead runs only when bytes are already there. The socket check is a thin adapter excluded
from coverage under ADR-0083; tests inject the check.
