# ADR-1807 — `-m` ends a transfer whatever it is stuck in

- **Status:** Accepted
- **Date:** 2026-12-23
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"; BL-7156, STD-618).
- **Amends:** ADR-0878 (its peek no longer waits)
- **Amended by:** ADR-1824 (over HTTP/2 only the wait for a write is cancelled, so point 3 applies once the connection closes)
- **Amended by BL-7496:** point 4's limit is 3 s, not 2 s, so that it is longer than the 2 s a mail handler waits for its
  end-of-session reply (BL-7058).

## Context

HTTP/2 uploads over TLS hung for good on Windows, and `-m` did not end them. A dump of a hung `curl.exe` showed the
upload's thread inside Winsock `recv`, called by `StreamConnection.HasUnreadEnd`, ADR-0878's look for an unread FIN
before each write. The check asked whether the socket was readable and then peeked with a blocking receive. HTTP/2
keeps a read pending on the same socket, and that read could take the bytes between the two calls. The peek then
waited for bytes the server would send only after the upload it was holding up. Being a synchronous call with no
token, it also ignored `-m`. The check runs on Windows alone, so Linux never hung.

Read, not measured: `SslStream` (.NET 10.0.16) waits without the caller's token when a write meets a TLS 1.3
post-handshake message being answered, so a write could be deaf to `-m` there too.

## Decision

1. No receive on a socket's write or shutdown path waits: the socket is put in non-blocking mode for that one call.
2. A cancelled write on an `SslStream` connection returns at once, whatever `SslStream` does with the token.
3. After a write left unfinished nothing more is written on that connection: no `close_notify` (which waited up to
   5 s) and no RST_STREAM (which waited up to 1 s). Neither could be read behind a cut record or frame.
4. As a backstop for a cause not known today, `MaxTimeWatchdog` gives an attempt 3 s to end once `-m` has cancelled
   it, then gives up on it with the same exit 28. 3 s is above the 1 s a handler's own cleanup may take (ADR-1421),
   so an attempt that does end keeps its report. The 3 s run on the
   system's clock, not the transfer's. An attempt given up on loses its `-w` times and end points.

## Consequences

Points 1 to 3 add no wait of their own, and point 4 at most its 3 s. When the last write did finish, the RST_STREAM that
follows `-m` may still wait its second for a peer that stopped reading (ADR-1421). The backstop cannot help an attempt that blocks its thread before its first asynchronous wait, as the caller is then on that thread.