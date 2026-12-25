# ADR-1951: a connection that fails a write during a TLS handshake is worded as a send failure

- **Status:** Accepted
- **Date:** 2026-12-25
- **Amends:** ADR-1122 (the exit code of an `IOException` or `SocketException` while a MASQUE tunnel opens)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7357.

## Context

A server or HTTPS proxy that drops the connection during the TLS handshake is noticed by whichever comes first, the client's next
read or its next write. Curl named every such failure `Recv failure`. The MASQUE connector passed .NET's own text on, with exit 7.

Measured on 2026-12-24 and 2026-12-25 with curl 8.24.0 on Windows (a Schannel build) and Linux (OpenSSL), against a loopback server and an
HTTPS proxy, forwarding and tunnelling, with and without `-k`; the three answered alike. The reset is a TCP reset.

| The peer drops the connection | curl 8.24.0, Windows | curl 8.24.0, Linux |
|---|---|---|
| reset at once after accepting it | 35, `Send failure: ` (once `Recv failure: `) | 35, `Send failure: ` |
| reset after the ClientHello | 35, `Recv failure: ` | 35, `Recv failure: ` |
| reset with its flight, or 50 ms later | 35, either; TLS 1.3 also 55 `Send failure: ` or 56 `Recv failure: ` | 35, either; TLS 1.3 also 56 `Recv failure: ` |
| reset 1 s after its flight, TLS 1.2 | 35, `Recv failure: ` | 35, `Recv failure: ` |
| reset 3 s after its flight, TLS 1.3 (the client's handshake is over) | 56, `Recv failure: ` | 56, `Recv failure: ` |
| close at any of these points | curl's words for the missing end, as Curl's | the same |
The text after the prefix is `Connection was reset` on Windows and `Connection reset by peer` on Linux.

## Decision

- A failed write during the handshake ends it with exit 35 and `Send failure: `, a failed read with `Recv failure: `, each followed by
  the platform's words for the socket error. `ConnectionStream` remembers that a write failed, and `HandshakeWriteFailedException`
  carries it to `TlsFailureMessages`, for both `SslStream` and the hand-built client.
- After the handshake, a MASQUE tunnel whose request or `ADDRESS_REQUEST` cannot be written ends with exit 55, and one whose reply cannot
  be read ends with exit 56, in curl's words, as curl's own CONNECT to an HTTPS proxy does. curl has no MASQUE option, so this follows
  its nearest equivalent. What the proxy itself refuses or gets wrong stays exit 7.

## Consequences

Whether a dropped connection is a send or a receive failure still depends on timing, in curl as in Curl: a write that beats the reset
succeeds, and the read behind it fails.
