# ADR-1993: Every protocol ends with what TLS refused, as the engine names it

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7432. It closes what ADR-1991 left open.

## Context

Measured on 2026-12-27 with curl 8.24.0 against a server on the same computer. It sent a malformed NewSessionTicket, or an empty
CertificateRequest, before the first byte of plaintext and after each step of the conversation: 60 cases over `gophers`, `wss`, `mqtts`,
`smtps`, `pop3s`, `imaps` and `ftps`, its data connection included.

| Build | curl |
|---|---|
| Schannel (Windows 11) | exit 35 when a receive meets the message, exit 55 when a send does; both with `schannel: next InitializeSecurityContext failed: ...` |
| OpenSSL 3.5.10 (Linux) | exit 56 in every case, with `OpenSSL SSL_read: ...: error:0A00009F:SSL routines::length mismatch, errno 0` |

Exit 55 came when the message arrived together with the server's reply. It depends on timing: 8 of the 60 cases in one run of curl, and other
cases in the next.
`ldaps` gave exit 38 on Windows, as Curl does. The Linux curl has no `ldaps`.

Curl gave exit 56 on Windows, and over `ftps` a text of its own on both builds, `response reading failed (errno: N)`. After a failed read that
came with plaintext, the next send gave exit 55 with `Failed sending data to the peer`.

## Decision

- One place decides, not seven protocol libraries. A TLS connection notes what it refused in `TransferTlsRefusal`, and
  `EndPointReportingProtocolHandler`, which wraps the handler of every scheme, names it in the result.
- A failed receive (56) takes the refusal's exit code and text. A failed send (55) takes the text alone. Any other result stays as it is.
- The note travels with the asynchronous flow of the transfer. So it holds for a connection upgraded in place and for FTP's data
  connection, and never reaches a transfer that runs beside it.
- `http` and `https` are left out: HTTP names the refusal itself (ADR-1991), and may have gone on over another connection since.

## Consequences

- An extended protocol over TLS gets the same exit code and text.
- With `-v`, `ftps` still writes its own `response reading failed` line after the line of the refusal. curl writes the refusal alone.
- Data that libcurl's `curl_easy_recv` or `curl_ws_recv` reads after a transfer is not covered: no transfer runs then.
