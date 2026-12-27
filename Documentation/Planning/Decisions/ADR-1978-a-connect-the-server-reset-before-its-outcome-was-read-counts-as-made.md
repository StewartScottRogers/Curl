# ADR-1978: a connect the server reset before its outcome was read counts as made

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7388.

## Context

On Linux a server that accepts a connection and resets it at once ends .NET's connect with `ConnectionReset`, so Curl said exit 7,
`Could not connect to server`. curl 8.24.0 has seen the connect succeed by then and fails at its first send or receive. A refused
connect is `ConnectionRefused`.

Measured on 2026-12-26 on Linux with curl 8.24.0 (OpenSSL), 10 runs each, against a loopback server that accepts and resets:

| Transfer | curl 8.24.0 |
|---|---|
| `https://`, `-k` and `--cacert`; an HTTPS proxy, forwarding and tunnelling | 35, `Send failure: Connection reset by peer` |
| `http://`, GET and `-d`; an HTTP proxy, forwarding and tunnelling; `ftp://` | 56, `Recv failure: Connection reset by peer` |
| `-x socks5h://`, `-x socks4a://` | 97, `Recv failure: Connection reset by peer` |
| a port nothing listens on | 7, `Failed to connect to ...` |

## Decision

- A dial that fails with `ConnectionReset` gives a connection (`ResetOnAcceptTcpDialer`, `ResetOnAcceptConnection`), not a
  connect failure.
- Every read of that connection fails with the reset. A write is taken, except one that opens a TLS handshake record
  (`0x16 0x03`), which fails with it: curl's ClientHello goes after the reset has arrived, its cleartext requests before.

## Consequences

Which of send or receive meets the reset is timing in curl; Curl fixes each to what curl gave in every run. Windows is unaffected:
its connect does not report a reset that follows the handshake.
