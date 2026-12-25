# ADR-1944: A TLS connection dropped without close_notify is worded by the TLS library in every protocol

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7344)
- Amends: [ADR-0166](ADR-0166-ldap-is-hand-built-on-iconnection-and-answers-as-each-platforms-winldap-or-openldap-curl-build.md) (the OpenLDAP build's text for a
  server that closes)

## Context

FTP, HTTP, Gopher, MQTT and WebSocket named `MissingCloseNotifyException` themselves; the other protocols printed their general text for exit 56. curl 8.24.0 was
measured on 2026-12-24 against a TLS 1.2 server that drops the connection without `close_notify`:

| Transfer | Windows, LibreSSL | Linux, OpenSSL 3.5.10 |
| --- | --- | --- |
| IMAP, POP3, SMTP; DICT and RTSP through an HTTPS proxy | 56 `Connection closed abruptly` | 56 `Unexpected TLS EOF (missing close_notify)` |
| Telnet through an HTTPS proxy, after data | 0, no message | 56 `Unexpected TLS EOF (missing close_notify)` |
| LDAPS, before the bind's answer | 38, WinLDAP's text | 7 `Unexpected TLS EOF (missing close_notify)` |
| LDAPS, during the search | 38, WinLDAP's text | 56 `Unexpected TLS EOF (missing close_notify)` |

In the OpenLDAP build, `-v` writes the TLS text first and then `LDAP local: connecting ldap_result Can't contact LDAP server` (or `search ldap_result`): curl prints the
first error a transfer reports.

## Decision

- `CurlSocketErrorText.ReceiveFailure` gives the exception's own message, so every protocol that words a failed read through it prints the TLS library's text.
- The OpenLDAP dialect keeps its exit codes, prints the TLS text and writes both lines under `-v` (`LdapSearchOutcome`). The WinLDAP dialect is unchanged.

## Consequences

- On Windows Curl prints the Schannel build's text, `schannel: server closed abruptly (missing close_notify)`, as it does for the protocols above. No Schannel build of
  curl 8.24.0 was available, so that text is not measured for these protocols.
- SMB, an extension, gets the text too; DNS over TCP already printed it.

## Alternatives considered

- **Name the exception in each protocol library.** The same line in eight libraries, and the next protocol would miss it again. Rejected.
